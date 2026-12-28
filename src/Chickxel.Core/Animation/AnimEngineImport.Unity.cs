using System.Globalization;
using System.Numerics;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

// Unity: 프리팹(GameObject·Transform 계층, SpriteRenderer, Animator) → 오브젝트와 처음 값, Controller의 상태마다 클립 → 애니메이션, 클립 곡선 → 키.
// 단위는 내보내기(AnimEngineExport.Unity.cs)의 반대: 유닛 × 유닛당 픽셀 → 픽셀, y·z 뒤집기(Unity는 y 위, 카메라가 −z에서 봄), 회전 y·z 부호 뒤집기.
// Animator는 클립에 없는 값을 프리팹 값으로 되돌리므로(Write Defaults) 프리팹 값 = 기본값, 클립 곡선 = 그 애니메이션의 키가 그대로 맞는다.
// Unity의 알파는 부모를 따르지 않고 우리 불투명도는 부모 것을 곱하므로, 부모 그림의 알파로 나눠 넣거나(나눌 수 없으면) 부모의 그림을 자식 오브젝트로 떼어 낸다.
public static partial class AnimEngineImport
{
    /// <summary>스프라이트 참조: 텍스처 <c>.meta</c>의 guid와 텍스처 안 스프라이트의 fileID.</summary>
    private sealed record UnitySprite(string Guid, long Id);

    private sealed class UnityRenderer
    {
        public UnitySprite? Sprite;
        public double Alpha = 1;
        public bool Enabled = true, FlipX, FlipY;
        public long Layer, Order;
    }

    /// <summary>클립 하나에서 오브젝트 하나에 걸린 곡선(성분마다 — 시각은 클립 처음부터의 초).</summary>
    private sealed class UnityCurves
    {
        public BezierCurve[]? Position, Euler, Scale, Quaternion;
        public int RotationOrder = 4;
        public BezierCurve? Active, Alpha, Enabled;
        public List<(double Time, UnitySprite? Sprite)>? Sprites;
        public bool HasTransform => Position is not null || Euler is not null || Scale is not null || Quaternion is not null;
    }

    private sealed class UnityNode
    {
        public string Name = "";
        public bool Active = true, HasAnimator;
        public Vector3 Position, Scale = Vector3.One, Hint;
        public Quaternion Rotation = Quaternion.Identity;
        public UnityNode? Parent;
        public readonly List<UnityNode> Children = [];
        public UnityRenderer? Renderer;
        /// <summary>SpriteRenderer가 이 오브젝트 원점에서 떨어진 만큼(유닛 — 그림만 단 자식을 합쳤을 때).</summary>
        public double ShiftX, ShiftY;
        public string? Controller;
        public readonly List<(string Guid, long Id)> LegacyClips = [];
        /// <summary>이 오브젝트에 달린 스크립트(MonoBehaviour)의 guid — 이벤트를 받는 스크립트를 찾을 때 씀.</summary>
        public readonly List<string> Scripts = [];
        /// <summary>건너뛴 자식(다른 프리팹을 넣은 것)의 이름.</summary>
        public readonly HashSet<string> Nested = new(StringComparer.Ordinal);
        /// <summary>애니메이션 번호 → 이 오브젝트의 곡선.</summary>
        public readonly Dictionary<int, UnityCurves> Curves = [];
        public AnimObject? Object;
        /// <summary>그림 프레임 번호(스프라이트마다)와 빈 프레임 번호(없으면 −1).</summary>
        public readonly Dictionary<UnitySprite, int> Frames = [];
        public int Blank = -1;

        public UnityCurves Of(int action) => Curves.TryGetValue(action, out var c) ? c : Curves[action] = new UnityCurves();

        public IEnumerable<UnityNode> SelfAndDescendants()
        {
            yield return this;
            foreach (var c in Children)
                foreach (var d in c.SelfAndDescendants()) yield return d;
        }
    }

    private sealed class UnityClip
    {
        public string Name = "";
        public double SampleRate = 60, Stop;
        public bool Loop;
        public readonly Dictionary<string, UnityCurves> Paths = new(StringComparer.Ordinal);
        public readonly List<UnityEvent> Events = [];

        public UnityCurves Of(string path) => Paths.TryGetValue(path, out var c) ? c : Paths[path] = new UnityCurves();
    }

    // ───────────── 프로젝트 안에서 에셋 찾기 ─────────────

    /// <summary>
    /// guid → 에셋 파일. 고른 파일의 폴더를 먼저 보고, 없으면 그 위의 <c>Assets</c> 폴더(Unity 프로젝트 — 옆에 <c>ProjectSettings</c>) 전체의 <c>.meta</c>를
    /// 한 번 훑는다(guid 줄만 읽음). 프로젝트 밖이면 고른 파일의 폴더 아래만. 찾는 파일은 늘 이 뿌리 안이다.
    /// </summary>
    private sealed class UnityAssets
    {
        private readonly Dictionary<string, string> _paths = new(StringComparer.OrdinalIgnoreCase);
        private readonly Job _job;
        private readonly string _near;
        private bool _all;
        private int _seen;

        public string Root { get; }

        public UnityAssets(string file, Job job)
        {
            _job = job;
            _near = Path.GetDirectoryName(file)!;
            Root = _near;
            for (var dir = new DirectoryInfo(_near); dir is not null; dir = dir.Parent)
                if (dir.Name.Equals("Assets", StringComparison.OrdinalIgnoreCase) && dir.Parent is { } project
                    && Directory.Exists(Path.Combine(project.FullName, "ProjectSettings")))
                {
                    Root = dir.FullName;
                    break;
                }
            Index(_near, recursive: false);
        }

        private static EnumerationOptions Options(bool recursive) => new()
        {
            RecurseSubdirectories = recursive,
            IgnoreInaccessible = true,
            // 폴더 링크는 따라가지 않는다(뿌리 밖으로 나가지 않게)
            AttributesToSkip = FileAttributes.ReparsePoint,
        };

        private void Index(string folder, bool recursive)
        {
            var buffer = new byte[512];
            foreach (var meta in Directory.EnumerateFiles(folder, "*.meta", Options(recursive)))
            {
                if ((++_seen & 255) == 0)
                {
                    _job.Check();
                    _job.Report(_seen);
                }
                if (ReadGuid(meta, buffer) is { } guid) _paths.TryAdd(guid, meta[..^5]);
            }
        }

        /// <summary><c>.meta</c> 앞부분에서 guid 줄만 읽는다.</summary>
        private static string? ReadGuid(string meta, byte[] buffer)
        {
            try
            {
                using var stream = new FileStream(meta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
                int n = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
                var head = System.Text.Encoding.ASCII.GetString(buffer, 0, n);
                int at = head.IndexOf("guid: ", StringComparison.Ordinal);
                if (at < 0 || at + 38 > head.Length) return null;
                var guid = head.Substring(at + 6, 32);
                return guid.All(Uri.IsHexDigit) ? guid.ToLowerInvariant() : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>그 guid의 에셋 파일(없으면 null).</summary>
        public string? Find(string guid)
        {
            if (_paths.TryGetValue(guid, out var path)) return path;
            if (_all) return null;
            _all = true;
            Index(Root, recursive: true);
            return _paths.GetValueOrDefault(guid);
        }

        /// <summary>에셋 파일의 guid(<c>.meta</c>가 없으면 null).</summary>
        public static string? GuidOf(string asset) => ReadGuid(UnityMeta.GetMetaPath(asset), new byte[512]);

        /// <summary>
        /// 그 guid를 가리키는 <paramref name="extension"/> 파일 하나: 고른 파일의 폴더에서 먼저, 없으면 뿌리 전체에서(이름 차례로 처음 것). 없으면 null.
        /// </summary>
        public string? Referrer(string guid, string extension)
        {
            foreach (bool recursive in (bool[])[false, true])
            {
                var folder = recursive ? Root : _near;
                foreach (var file in Directory.EnumerateFiles(folder, "*" + extension, Options(recursive)).Order(StringComparer.OrdinalIgnoreCase))
                {
                    _job.Check();
                    _job.Report(++_seen);
                    try
                    {
                        if (new FileInfo(file).Length <= MaxTextBytes && File.ReadAllText(file).Contains("guid: " + guid, StringComparison.OrdinalIgnoreCase)) return file;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                    }
                }
            }
            return null;
        }
    }

    // ───────────── 스프라이트 ─────────────

    /// <summary>스프라이트 참조 → 잘라 낸 그림·피벗 픽셀(왼쪽 위 원점)·유닛당 픽셀. 텍스처·메타는 한 번만 읽는다.</summary>
    private sealed class UnitySprites(UnityAssets assets, Job job)
    {
        private sealed record Texture(string Path, UnityMetaInfo Meta, Dictionary<long, string> Names);

        private readonly Dictionary<string, Texture?> _textures = new(StringComparer.Ordinal);
        private readonly Dictionary<UnitySprite, (PixelImage Image, double PivotX, double PivotY, double Ppu)?> _sprites = [];
        private readonly Dictionary<(UnitySprite, double, bool, bool), PixelImage?> _variants = [];

        private Texture? TextureOf(string guid)
        {
            if (_textures.TryGetValue(guid, out var known)) return known;
            Texture? texture = null;
            if (assets.Find(guid) is not { } path) job.Warn(CoreStrings.FormatEngineImport_Warning_SpriteMissing(guid: guid[..8]));
            else
            {
                try
                {
                    var yaml = ReadText(UnityMeta.GetMetaPath(path));
                    // 겹침이 한도를 넘는 메타는 읽지 않는다(MiniYaml·UnityMeta가 겹친 만큼 깊이 들어감)
                    if (YamlTooDeep(yaml)) throw new InvalidDataException(CoreStrings.FormatEngineImport_UnityUnreadable(name: Path.GetFileName(path)));
                    // 예전 Unity(2018 이하): 스프라이트 fileID → 이름 표
                    var names = new Dictionary<long, string>();
                    YamlNode? root;
                    try { root = MiniYaml.Parse(yaml); }
                    catch (Exception) { root = null; }
                    if (root?["TextureImporter"]?["fileIDToRecycleName"] is YamlMapping table)
                        foreach (var (key, value) in table.Entries)
                            if (long.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) && value.Text is { } name) names.TryAdd(id, name);
                    texture = new Texture(path, UnityMeta.Parse(yaml), names);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    job.Warn(CoreStrings.FormatEngineImport_Warning_TextureUnreadable(name: Path.GetFileName(path)));
                }
            }
            return _textures[guid] = texture;
        }

        public (PixelImage Image, double PivotX, double PivotY, double Ppu)? Find(UnitySprite sprite)
        {
            if (_sprites.TryGetValue(sprite, out var known)) return known;
            return _sprites[sprite] = Load(sprite);
        }

        private (PixelImage Image, double PivotX, double PivotY, double Ppu)? Load(UnitySprite sprite)
        {
            if (TextureOf(sprite.Guid) is not { } texture || job.Texture(texture.Path) is not { } image) return null;
            var meta = texture.Meta;
            double ppu = meta.PixelsPerUnit > 0 ? meta.PixelsPerUnit : SpriteSettings.DefaultPixelsPerUnit;
            var cell = meta.Sprites.FirstOrDefault(s => s.InternalId == sprite.Id && s.InternalId != 0);
            if (cell is null && (meta.InternalIdToName.FirstOrDefault(n => n.Id == sprite.Id).Name ?? texture.Names.GetValueOrDefault(sprite.Id)) is { } name)
                cell = meta.Sprites.FirstOrDefault(s => s.Name == name);
            if (cell is null)
            {
                // 칸이 없는 텍스처(Single): 텍스처 전체가 스프라이트 하나
                if (meta.Sprites.Count == 0 || meta.SpriteMode == SpriteMode.Single)
                    return (image, meta.SpritePivot.X * image.Width, (1 - meta.SpritePivot.Y) * image.Height, ppu);
                job.Warn(CoreStrings.FormatEngineImport_Warning_SpriteMissing(guid: Path.GetFileName(texture.Path)));
                return null;
            }
            var rect = cell.ToTopLeftRect(image.Height);
            var inside = System.Drawing.Rectangle.Intersect(rect, image.Bounds);
            if (inside.Width < 1 || inside.Height < 1)
            {
                job.Warn(CoreStrings.FormatEngineImport_Warning_SpriteMissing(guid: Path.GetFileName(texture.Path)));
                return null;
            }
            job.CountPicture(inside.Width, inside.Height);
            // 피벗은 메타에 적힌 칸 기준(칸이 그림 밖으로 나가 잘렸으면 그만큼 옮김)
            double pivotX = cell.Pivot.X * rect.Width - (inside.X - rect.X), pivotY = (1 - cell.Pivot.Y) * rect.Height - (inside.Y - rect.Y);
            return (inside == image.Bounds ? image : image.Crop(inside), pivotX, pivotY, ppu);
        }

        /// <summary>
        /// 오브젝트에 놓을 모습: 장면 유닛당 픽셀 <paramref name="ppu"/>에 맞춘 크기(스프라이트의 값이 다르면 가장 가까운 픽셀로 늘이거나 줄임), 뒤집기.
        /// 피벗은 <paramref name="shiftX"/>·<paramref name="shiftY"/>(픽셀 — 렌더러가 오브젝트 원점에서 떨어진 만큼)를 뺀 자리.
        /// </summary>
        public Look? LookOf(UnitySprite sprite, double ppu, bool flipX, bool flipY, double shiftX, double shiftY)
        {
            if (Find(sprite) is not { } found) return null;
            double scale = ppu / found.Ppu;
            if (Math.Abs(scale - 1) < 1e-6) scale = 1;
            var key = (sprite, scale, flipX, flipY);
            if (!_variants.TryGetValue(key, out var image))
            {
                image = found.Image;
                if (scale != 1)
                {
                    job.Warn(CoreStrings.FormatEngineImport_Warning_PixelsPerUnit(from: Clean(found.Ppu), to: Clean(ppu)));
                    image = Resized(image, scale, job);
                }
                if (image is not null && (flipX || flipY)) image = Flipped(image, flipX, flipY);
                _variants[key] = image;
            }
            if (image is null) return null;
            double pivotX = found.PivotX * scale, pivotY = found.PivotY * scale;
            if (flipX) pivotX = image.Width - pivotX;
            if (flipY) pivotY = image.Height - pivotY;
            return new Look(string.Create(CultureInfo.InvariantCulture, $"{sprite.Guid}:{sprite.Id}:{scale:R}:{flipX}:{flipY}"), image, pivotX - shiftX, pivotY - shiftY);
        }

        private static string Clean(double v) => v.ToString("0.###", CultureInfo.CurrentCulture);
    }

    // ───────────── 프리팹 ─────────────

    /// <summary>프리팹을 읽어 맨 위 오브젝트와 Animator(없으면 레거시 Animation)가 달린 오브젝트(없으면 맨 위)를 돌려준다.</summary>
    private static (UnityNode Root, UnityNode Animator) ReadUnityPrefab(string path, Job job)
    {
        var docs = UnityDocs(ReadText(path), Path.GetFileName(path));
        var objects = new Dictionary<long, UnityNode>();
        var transforms = new Dictionary<long, (UnityNode Node, long Father, List<long> Children)>();
        var nested = new List<(long Parent, string Name)>();
        UnityNode Node(long gameObject)
        {
            if (objects.TryGetValue(gameObject, out var node)) return node;
            if (objects.Count >= MaxNodes) throw new InvalidDataException(CoreStrings.EngineImport_TooManyObjects);
            return objects[gameObject] = new UnityNode();
        }
        static Vector3 Vector(YamlNode? v, float fallback = 0)
            => new((float)Number(v?["x"], fallback), (float)Number(v?["y"], fallback), (float)Number(v?["z"], fallback));
        foreach (var doc in docs)
        {
            job.Check();
            if (doc.Stripped) continue;
            switch (doc.ClassId)
            {
                case 1:
                {
                    var node = Node(doc.Id);
                    node.Name = doc.Body["m_Name"]?.Text ?? "";
                    node.Active = Integer(doc.Body["m_IsActive"], 1) != 0;
                    break;
                }
                // Transform, RectTransform(UI — 자리만 읽음)
                case 4 or 224:
                {
                    var body = doc.Body;
                    var node = Node(Reference(body["m_GameObject"]).Id);
                    node.Position = Vector(body["m_LocalPosition"]);
                    node.Scale = Vector(body["m_LocalScale"], 1);
                    node.Hint = Vector(body["m_LocalEulerAnglesHint"]);
                    var q = body["m_LocalRotation"];
                    var rotation = new Quaternion((float)Number(q?["x"]), (float)Number(q?["y"]), (float)Number(q?["z"]), (float)Number(q?["w"], 1));
                    node.Rotation = rotation.LengthSquared() > 1e-12f && float.IsFinite(rotation.LengthSquared()) ? Quaternion.Normalize(rotation) : Quaternion.Identity;
                    transforms[doc.Id] = (node, Reference(body["m_Father"]).Id, [.. (body["m_Children"]?.Items ?? []).Select(c => Reference(c).Id)]);
                    break;
                }
                case 212:
                {
                    var body = doc.Body;
                    var sprite = Reference(body["m_Sprite"]);
                    var color = body["m_Color"];
                    if (Number(color?["r"], 1) < 0.999 || Number(color?["g"], 1) < 0.999 || Number(color?["b"], 1) < 0.999) job.Warn(CoreStrings.EngineImport_Warning_Tint);
                    if (Integer(body["m_DrawMode"]) != 0) job.Warn(CoreStrings.EngineImport_Warning_DrawMode);
                    Node(Reference(body["m_GameObject"]).Id).Renderer = new UnityRenderer
                    {
                        Sprite = sprite.Guid is { } guid && sprite.Id != 0 ? new UnitySprite(guid, sprite.Id) : null,
                        Alpha = Math.Clamp(Number(color?["a"], 1), 0, 1),
                        Enabled = Integer(body["m_Enabled"], 1) != 0,
                        FlipX = Integer(body["m_FlipX"]) != 0,
                        FlipY = Integer(body["m_FlipY"]) != 0,
                        Layer = Integer(body["m_SortingLayer"]),
                        Order = Integer(body["m_SortingOrder"]),
                    };
                    break;
                }
                case 95:
                {
                    var node = Node(Reference(doc.Body["m_GameObject"]).Id);
                    node.HasAnimator = true;
                    node.Controller = Reference(doc.Body["m_Controller"]).Guid;
                    break;
                }
                // 레거시 Animation
                case 111:
                {
                    var node = Node(Reference(doc.Body["m_GameObject"]).Id);
                    node.HasAnimator = true;
                    foreach (var clip in (doc.Body["m_Animations"]?.Items ?? []).Prepend(doc.Body["m_Animation"]!))
                        if (Reference(clip) is { Guid: { } guid, Id: var id } && !node.LegacyClips.Contains((guid, id))) node.LegacyClips.Add((guid, id));
                    break;
                }
                // 넣은 다른 프리팹(Nested Prefab — VFX 등): 건너뜀
                case 1001:
                {
                    var modification = doc.Body["m_Modification"];
                    var name = modification?["m_Modifications"]?.Items.FirstOrDefault(m => m["propertyPath"]?.Text == "m_Name")?["value"]?.Text ?? "";
                    nested.Add((Reference(modification?["m_TransformParent"]).Id, name));
                    job.Warn(CoreStrings.FormatEngineImport_Warning_NestedPrefab(name: name));
                    break;
                }
                case 198 or 199 or 96 or 120:
                    job.Warn(CoreStrings.EngineImport_Warning_Particles);
                    break;
                case 137 or 23 or 33:
                    job.Warn(CoreStrings.EngineImport_Warning_Mesh);
                    break;
                // 스크립트: SpriteSkin(뼈대 스키닝)은 알리고, 달린 오브젝트에 스크립트 guid를 적어 둔다(내용은 해석하지 않고 줄만 훑음 — 직렬화한 값이 큰 스크립트도 있음)
                case 114:
                    if (doc.Mentions("m_BoneTransforms")) job.Warn(CoreStrings.EngineImport_Warning_Skinning);
                    if (doc.InlineReference("m_Script").Guid is { } script && doc.InlineReference("m_GameObject").Id is not 0 and var owner) Node(owner).Scripts.Add(script);
                    break;
            }
        }

        // 계층: 부모의 자식 차례대로(없는 자식·고리는 건너뜀), 부모만 적힌 것은 뒤에
        void Attach(UnityNode parent, UnityNode child)
        {
            if (child.Parent is not null || child == parent) return;
            for (var p = parent; p is not null; p = p.Parent)
                if (p == child) return;
            child.Parent = parent;
            parent.Children.Add(child);
        }
        foreach (var (node, _, children) in transforms.Values)
            foreach (long c in children)
                if (transforms.TryGetValue(c, out var child)) Attach(node, child.Node);
        foreach (var (node, father, _) in transforms.Values)
            if (father != 0 && transforms.TryGetValue(father, out var parent)) Attach(parent.Node, node);
        foreach (var (parent, name) in nested)
            if (transforms.TryGetValue(parent, out var owner)) owner.Node.Nested.Add(name);
        // 깊이 한도는 여기서(재귀 없이 부모 사슬을 세어) — 뒤의 계층 훑기가 깊이만큼 재귀한다
        foreach (var (node, _, _) in transforms.Values)
        {
            int depth = 0;
            for (var p = node.Parent; p is not null; p = p.Parent)
                if (++depth > MaxDepth) throw new InvalidDataException(CoreStrings.EngineImport_TooManyObjects);
        }

        var roots = transforms.Values.Select(t => t.Node).Where(n => n.Parent is null).ToList();
        if (roots.Count == 0) throw new InvalidDataException(CoreStrings.FormatEngineImport_NoObjects(name: Path.GetFileName(path)));
        var root = roots[0];
        if (roots.Count > 1)
        {
            // 맨 위가 여럿(프리팹이 아닌 씬 조각): 이름 없는 맨 위 아래로 모음
            root = new UnityNode { Name = Path.GetFileNameWithoutExtension(path) };
            foreach (var r in roots) Attach(root, r);
        }
        var animators = root.SelfAndDescendants().Where(n => n.HasAnimator).ToList();
        if (animators.Count > 1) job.Warn(CoreStrings.FormatEngineImport_Warning_OtherAnimators(name: animators[0].Name));
        return (root, animators.Count > 0 ? animators[0] : root);
    }

    // ───────────── Controller ─────────────

    /// <summary>Controller의 상태마다 (이름, 클립 guid, 클립 fileID) — 기본 상태가 먼저, 같은 클립은 한 번. 블렌드 트리는 그 안의 클립마다.</summary>
    private static List<(string Name, string Guid, long Id)> ReadUnityController(string path, Job job)
    {
        var docs = UnityDocs(ReadText(path), Path.GetFileName(path));
        var byId = docs.Where(d => !d.Stripped).GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.First());
        var clips = new List<(string Name, string Guid, long Id)>();
        void Motion(string name, YamlNode? motion, int depth)
        {
            var (id, guid) = Reference(motion);
            if (guid is not null)
            {
                if (!clips.Any(c => c.Guid == guid && c.Id == id)) clips.Add((name, guid, id));
            }
            else if (id != 0 && depth < 16 && byId.TryGetValue(id, out var tree) && tree.ClassId == 206)
            {
                job.Warn(CoreStrings.EngineImport_Warning_BlendTree);
                foreach (var child in tree.Body["m_Childs"]?.Items ?? []) Motion("", child["m_Motion"], depth + 1);
            }
        }
        void Machine(long id, int depth)
        {
            if (depth > 16 || !byId.TryGetValue(id, out var doc) || doc.ClassId != 1107) return;
            long first = Reference(doc.Body["m_DefaultState"]).Id;
            var states = (doc.Body["m_ChildStates"]?.Items ?? []).Select(s => Reference(s["m_State"]).Id).ToList();
            foreach (long state in states.OrderBy(s => s == first ? 0 : 1))
                if (byId.TryGetValue(state, out var s) && s.ClassId == 1102) Motion(s.Body["m_Name"]?.Text ?? "", s.Body["m_Motion"], 0);
            foreach (var sub in doc.Body["m_ChildStateMachines"]?.Items ?? []) Machine(Reference(sub["m_StateMachine"]).Id, depth + 1);
        }
        foreach (var controller in docs.Where(d => d.ClassId == 91))
            foreach (var layer in controller.Body["m_AnimatorLayers"]?.Items ?? [])
                Machine(Reference(layer["m_StateMachine"]).Id, 0);
        return clips;
    }

    // ───────────── 클립 ─────────────

    private static UnityClip ReadUnityClip(string path, Job job)
    {
        var docs = UnityDocs(ReadText(path), Path.GetFileName(path));
        var body = docs.FirstOrDefault(d => d.ClassId == 74)?.Body ?? throw new InvalidDataException(CoreStrings.FormatEngineImport_NoClip(name: Path.GetFileName(path)));
        var settings = body["m_AnimationClipSettings"];
        double start = Number(settings?["m_StartTime"]);
        var clip = new UnityClip
        {
            Name = body["m_Name"]?.Text is { Length: > 0 } name ? name : Path.GetFileNameWithoutExtension(path),
            SampleRate = Number(body["m_SampleRate"], 60),
            Loop = Integer(settings?["m_LoopTime"]) != 0,
        };
        if (!(clip.SampleRate > 0) || !double.IsFinite(clip.SampleRate)) clip.SampleRate = 60;
        if (!double.IsFinite(start)) start = 0;
        int keyCount = 0;
        double last = 0;
        double Time(YamlNode key)
        {
            if (++keyCount > MaxKeys) throw new InvalidDataException(CoreStrings.FormatEngineImport_TooManyKeys(name: Path.GetFileName(path)));
            double t = Number(key["time"]) - start;
            if (double.IsFinite(t)) last = Math.Max(last, t);
            return t;
        }
        // 성분 여럿(벡터·쿼터니언)의 키 → 성분마다 곡선. 무게는 그쪽이 무게 있는 탄젠트일 때만(아니면 1/3)
        BezierCurve[] Vectors(YamlNode? curve, string[] axes)
        {
            var keys = axes.Select(_ => new List<EngineKey>()).ToArray();
            foreach (var k in curve?["m_Curve"]?.Items ?? [])
            {
                double t = Time(k);
                long weighted = Integer(k["weightedMode"]);
                for (int i = 0; i < axes.Length; i++)
                    keys[i].Add(new EngineKey(t, Number(k["value"]?[axes[i]]), Number(k["inSlope"]?[axes[i]]), Number(k["outSlope"]?[axes[i]]),
                        (weighted & 1) != 0 ? Number(k["inWeight"]?[axes[i]], AnimShape.DefaultWeight) : AnimShape.DefaultWeight,
                        (weighted & 2) != 0 ? Number(k["outWeight"]?[axes[i]], AnimShape.DefaultWeight) : AnimShape.DefaultWeight));
            }
            return [.. keys.Select(list => new BezierCurve(list))];
        }
        BezierCurve Scalar(YamlNode? curve)
        {
            var keys = new List<EngineKey>();
            foreach (var k in curve?["m_Curve"]?.Items ?? [])
            {
                double t = Time(k);
                long weighted = Integer(k["weightedMode"]);
                keys.Add(new EngineKey(t, Number(k["value"]), Number(k["inSlope"]), Number(k["outSlope"]),
                    (weighted & 1) != 0 ? Number(k["inWeight"], AnimShape.DefaultWeight) : AnimShape.DefaultWeight,
                    (weighted & 2) != 0 ? Number(k["outWeight"], AnimShape.DefaultWeight) : AnimShape.DefaultWeight));
            }
            return new BezierCurve(keys);
        }
        string[] xyz = ["x", "y", "z"];
        foreach (var c in body["m_PositionCurves"]?.Items ?? []) clip.Of(c["path"]?.Text ?? "").Position = Vectors(c["curve"], xyz);
        foreach (var c in body["m_ScaleCurves"]?.Items ?? []) clip.Of(c["path"]?.Text ?? "").Scale = Vectors(c["curve"], xyz);
        foreach (var c in body["m_EulerCurves"]?.Items ?? [])
        {
            var curves = clip.Of(c["path"]?.Text ?? "");
            curves.Euler = Vectors(c["curve"], xyz);
            curves.RotationOrder = (int)Math.Clamp(Integer(c["curve"]?["m_RotationOrder"], 4), 0, 5);
        }
        foreach (var c in body["m_RotationCurves"]?.Items ?? []) clip.Of(c["path"]?.Text ?? "").Quaternion = Vectors(c["curve"], ["x", "y", "z", "w"]);
        if ((body["m_CompressedRotationCurves"]?.Items.Count ?? 0) > 0) job.Warn(CoreStrings.FormatEngineImport_Warning_Curve(name: "m_CompressedRotationCurves"));

        foreach (var c in body["m_FloatCurves"]?.Items ?? [])
        {
            long classId = Integer(c["classID"]);
            string attribute = c["attribute"]?.Text ?? "", target = c["path"]?.Text ?? "";
            switch (classId, attribute)
            {
                case (1, "m_IsActive"): clip.Of(target).Active = Scalar(c["curve"]); break;
                case (212, "m_Color.a"): clip.Of(target).Alpha = Scalar(c["curve"]); break;
                case (212, "m_Enabled"): clip.Of(target).Enabled = Scalar(c["curve"]); break;
                case (212, "m_Color.r" or "m_Color.g" or "m_Color.b"): job.Warn(CoreStrings.EngineImport_Warning_Tint); break;
                case (114, _): job.Warn(CoreStrings.EngineImport_Warning_Script); break;
                case (95, _): job.Warn(CoreStrings.EngineImport_Warning_Humanoid); break;
                case (198 or 199 or 96 or 120, _): job.Warn(CoreStrings.EngineImport_Warning_Particles); break;
                default: job.Warn(CoreStrings.FormatEngineImport_Warning_Curve(name: attribute)); break;
            }
        }
        foreach (var c in body["m_PPtrCurves"]?.Items ?? [])
        {
            string attribute = c["attribute"]?.Text ?? "";
            if (Integer(c["classID"]) == 114) job.Warn(CoreStrings.EngineImport_Warning_Script);
            else if (Integer(c["classID"]) != 212 || attribute != "m_Sprite") job.Warn(CoreStrings.FormatEngineImport_Warning_Curve(name: attribute));
            else
            {
                var keys = new List<(double Time, UnitySprite? Sprite)>();
                foreach (var k in c["curve"]?.Items ?? [])
                {
                    double t = Time(k);
                    var (id, guid) = Reference(k["value"]);
                    if (double.IsFinite(t)) keys.Add((t, guid is not null && id != 0 ? new UnitySprite(guid, id) : null));
                }
                clip.Of(c["path"]?.Text ?? "").Sprites = [.. keys.OrderBy(k => k.Time)];
            }
        }
        foreach (var e in body["m_Events"]?.Items ?? [])
        {
            if (clip.Events.Count >= MaxKeys) break;
            double t = Number(e["time"]) - start;
            var (objectId, objectGuid) = Reference(e["objectReferenceParameter"]);
            if (double.IsFinite(t))
                clip.Events.Add(new UnityEvent(t, e["functionName"]?.Text ?? "", e["data"]?.Text ?? "", Number(e["floatParameter"]),
                    (int)Math.Clamp(Integer(e["intParameter"]), int.MinValue, int.MaxValue), objectId, objectGuid));
        }
        double stop = Number(settings?["m_StopTime"]) - start;
        clip.Stop = stop > 0 && double.IsFinite(stop) ? stop : last;
        // 곡선을 바꾸지 않는 키(끝에 덧붙은 키·성분끼리 시각을 맞춘 키)는 뺀다
        foreach (var curves in clip.Paths.Values)
        {
            static BezierCurve[]? Simplify(BezierCurve[]? set, double stop) => set is null ? null : [.. set.Select(c => c.Simplified(stop))];
            curves.Position = Simplify(curves.Position, clip.Stop);
            curves.Euler = Simplify(curves.Euler, clip.Stop);
            curves.Scale = Simplify(curves.Scale, clip.Stop);
            curves.Alpha = curves.Alpha?.Simplified(clip.Stop);
        }
        return clip;
    }

    // ───────────── 가져오기 ─────────────

    private static AnimScene ImportUnity(string path, Job job)
    {
        var assets = new UnityAssets(path, job);
        string ext = Path.GetExtension(path).ToLowerInvariant(), stem = Path.GetFileNameWithoutExtension(path);
        string? prefab = null, controller = null, picked = null;
        if (ext == ProjectExport.PrefabExtension) prefab = path;
        else if (ext == ProjectExport.ControllerExtension)
        {
            controller = path;
            if (UnityAssets.GuidOf(path) is { } guid) prefab = assets.Referrer(guid, ProjectExport.PrefabExtension);
        }
        else
        {
            // 클립: 그것을 쓰는 Controller → 그 Controller를 쓰는 프리팹(레거시 Animation이면 클립을 바로 가리키는 프리팹)
            picked = path;
            if (UnityAssets.GuidOf(path) is { } guid)
            {
                controller = assets.Referrer(guid, ProjectExport.ControllerExtension);
                if (controller is not null && UnityAssets.GuidOf(controller) is { } controllerGuid) prefab = assets.Referrer(controllerGuid, ProjectExport.PrefabExtension);
                prefab ??= assets.Referrer(guid, ProjectExport.PrefabExtension);
            }
        }

        UnityNode root, animator;
        if (prefab is not null)
        {
            (root, animator) = ReadUnityPrefab(prefab, job);
            // 프리팹의 Animator가 가리키는 Controller가 먼저(고른 Controller·클립을 쓰는 프리팹을 찾은 것이라 보통 같음)
            if (animator.Controller is { } guid && assets.Find(guid) is { } found) controller = found;
            else if (ext == ProjectExport.PrefabExtension) controller = null;
        }
        else
        {
            root = animator = new UnityNode { Name = stem };
            job.Warn(CoreStrings.EngineImport_Warning_NoPrefab);
        }

        // 애니메이션 목록: Controller의 상태 → 레거시 Animation의 클립 → 고른 클립
        var files = new List<(string Name, string File)>();
        void AddClip(string name, string guid, long id)
        {
            if (id != 7400000 || assets.Find(guid) is not { } file || !file.EndsWith(ProjectExport.ClipExtension, StringComparison.OrdinalIgnoreCase))
                job.Warn(CoreStrings.FormatEngineImport_Warning_ClipMissing(name: name.Length > 0 ? name : guid[..8]));
            else if (!files.Any(f => f.File.Equals(file, StringComparison.OrdinalIgnoreCase))) files.Add((name, file));
        }
        if (controller is not null)
            foreach (var (name, guid, id) in ReadUnityController(controller, job)) AddClip(name, guid, id);
        foreach (var (guid, id) in animator.LegacyClips) AddClip("", guid, id);
        if (picked is not null && !files.Any(f => f.File.Equals(picked, StringComparison.OrdinalIgnoreCase))) files.Add(("", picked));
        if (files.Count > MaxActions) throw new InvalidDataException(CoreStrings.EngineImport_TooManyAnimations);

        var clips = new List<(string Name, UnityClip Clip, bool Picked)>();
        foreach (var (name, file) in files)
        {
            job.Check();
            bool isPicked = picked is not null && file.Equals(picked, StringComparison.OrdinalIgnoreCase);
            try
            {
                var clip = ReadUnityClip(file, job);
                clips.Add((name.Length > 0 ? name : clip.Name, clip, isPicked));
            }
            catch (Exception ex) when (!isPicked && ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                job.Warn(CoreStrings.FormatEngineImport_Warning_ClipMissing(name: Path.GetFileName(file)));
            }
        }

        var scene = new AnimScene();
        if (clips.Count > 0) scene.Fps = (int)Math.Clamp(Math.Round(clips[0].Clip.SampleRate), 1, 120);
        double fps = scene.Fps;
        var lengths = clips.Select(c => (int)Math.Round(c.Clip.Stop * fps)).ToList();
        if (lengths.Any(l => l > MaxFrames)) throw new InvalidDataException(CoreStrings.EngineImport_TooLong);
        // 되풀이하는 클립은 끝 시각이 처음과 같은 때라 그 앞 프레임까지(끝 키를 두면 한 프레임 길어짐), 한 번 트는 클립은 끝 모습까지
        var lasts = clips.Select((c, a) => c.Clip.Loop ? Math.Max(0, lengths[a] - 1) : lengths[a]).ToList();

        // ── 곡선을 오브젝트에 건다(경로는 Animator 오브젝트 기준) ──
        for (int a = 0; a < clips.Count; a++)
            foreach (var (target, curves) in clips[a].Clip.Paths)
            {
                var node = ResolveUnityPath(animator, target, create: prefab is null, out bool skipped);
                if (node is null)
                {
                    if (!skipped) job.Warn(CoreStrings.FormatEngineImport_Warning_ObjectMissing(path: target));
                    continue;
                }
                bool picture = curves.Sprites is not null || curves.Alpha is not null || curves.Enabled is not null;
                if (picture && node.Renderer is null)
                {
                    if (prefab is null) node.Renderer = new UnityRenderer { Sprite = curves.Sprites?.FirstOrDefault().Sprite };
                    else
                    {
                        job.Warn(CoreStrings.FormatEngineImport_Warning_ObjectMissing(path: target));
                        curves.Sprites = null;
                        curves.Alpha = curves.Enabled = null;
                    }
                }
                node.Curves[a] = curves;
            }

        CollapseRendererChildren(root);
        double AlphaAt(UnityNode node, int action, int frame)
            => Math.Clamp(node.Curves.GetValueOrDefault(action)?.Alpha is { } curve ? curve.Value(frame / fps) : node.Renderer!.Alpha, 0, 1);
        SplitUninheritedAlpha(root, clips.Count, lasts, AlphaAt);

        // 맨 위 오브젝트가 아무 일도 하지 않으면(내보낸 프리팹의 {이름} 오브젝트) 빼고 그 자식을 맨 위에
        bool Still(UnityNode n) => n.Renderer is null && n.Curves.Count == 0 && n.Active && n.Children.Count > 0
                                   && Math.Abs(Quaternion.Dot(n.Rotation, Quaternion.Identity)) > 1 - 1e-6f && Vector3.Distance(n.Scale, Vector3.One) < 1e-5f;
        bool omitRoot = Still(root);

        // ── 그림: 장면의 유닛당 픽셀은 처음 찾은 스프라이트의 값 ──
        var sprites = new UnitySprites(assets, job);
        IEnumerable<UnitySprite?> SpritesOf(UnityNode node)
            => node.Curves.OrderBy(c => c.Key).SelectMany(c => c.Value.Sprites?.Select(k => k.Sprite) ?? []).Prepend(node.Renderer?.Sprite);
        double ppu = 0;
        foreach (var node in root.SelfAndDescendants())
        {
            if (node.Renderer is null) continue;
            foreach (var sprite in SpritesOf(node))
                if (sprite is not null && sprites.Find(sprite) is { } found)
                {
                    ppu = found.Ppu;
                    break;
                }
            if (ppu > 0) break;
        }
        if (ppu <= 0) ppu = SpriteSettings.DefaultPixelsPerUnit;
        scene.PixelsPerUnit = (float)ppu;

        // ── 오브젝트(프리팹 값 = 기본값) ──
        var nodes = new List<UnityNode>();
        void Build(UnityNode node, AnimObject? parent, int depth)
        {
            if (depth > MaxDepth) throw new InvalidDataException(CoreStrings.EngineImport_TooManyObjects);
            job.Check();
            var o = new AnimObject { Name = node.Name, ParentId = parent?.Id };
            node.Object = o;
            nodes.Add(node);
            scene.Objects.Add(o);
            SetBase(o, AnimProperty.PositionX, node.Position.X * ppu);
            SetBase(o, AnimProperty.PositionY, -node.Position.Y * ppu);
            SetBase(o, AnimProperty.PositionZ, -node.Position.Z * ppu);
            var euler = UnityEuler(node.Rotation, node.Hint);
            SetBase(o, AnimProperty.RotationX, euler.X);
            SetBase(o, AnimProperty.RotationY, euler.Y);
            SetBase(o, AnimProperty.RotationZ, euler.Z);
            SetBase(o, AnimProperty.ScaleX, node.Scale.X);
            SetBase(o, AnimProperty.ScaleY, node.Scale.Y);
            o.Visible = node.Active;
            if (node.Renderer is { } r)
            {
                // 프레임: 프리팹의 스프라이트 다음 클립들이 바꿔 끼우는 스프라이트(나온 차례), 스프라이트가 없는 때가 있으면 빈 프레임
                var looks = new List<Look?>();
                bool blank = !r.Enabled || node.Curves.Values.Any(c => c.Enabled is not null);
                foreach (var sprite in SpritesOf(node))
                {
                    if (sprite is null || node.Frames.ContainsKey(sprite)) blank |= sprite is null;
                    else if (sprites.LookOf(sprite, ppu, r.FlipX, r.FlipY, node.ShiftX * ppu, -node.ShiftY * ppu) is { } look)
                    {
                        node.Frames[sprite] = looks.Count;
                        looks.Add(look);
                    }
                    else blank = true;
                }
                if (blank || looks.Count == 0)
                {
                    node.Blank = looks.Count;
                    looks.Add(null);
                }
                SetPictures(o, looks, FrameMs(scene.Fps), job);
                o.BaseClip = new AnimClip(AnimClipKind.Frame, From: UnityFrame(node, r.Sprite, r.Enabled));
                SetBase(o, AnimProperty.Opacity, r.Alpha);
            }
            foreach (var child in node.Children) Build(child, o, depth + 1);
        }
        if (omitRoot)
            foreach (var child in root.Children) Build(child, null, 1);
        else Build(root, null, 0);

        // 우리 불투명도(부모 것을 곱함)의 기본값: 가장 가까운 그림 있는 조상의 알파로 나눈 값
        static UnityNode? PictureAncestor(UnityNode node)
        {
            for (var p = node.Parent; p is not null; p = p.Parent)
                if (p.Renderer is not null && p.Object is not null) return p;
            return null;
        }
        var opacity = new Dictionary<UnityNode, float>();
        foreach (var node in nodes)
            if (node.Renderer is { } r)
                opacity[node] = AnimEngineCurves.Clean(PictureAncestor(node)?.Renderer is { Alpha: > 1e-6 } above ? Math.Min(1, r.Alpha / above.Alpha) : r.Alpha);

        // ── 애니메이션마다 키 ──
        int active = 0;
        // 이벤트 함수 이름 → 마커 이름(치킥셀이 내보낸 받는 스크립트에서 — 이벤트가 있는 클립이 있을 때만 찾음)
        var receiverNames = new Lazy<Dictionary<string, string>>(() => UnityReceiverNames(root, assets));
        for (int a = 0; a < clips.Count; a++)
        {
            var (name, clip, isPicked) = clips[a];
            if (a > 0) scene.SelectAction(scene.AddAction(name));
            scene.Action.Name = name;
            scene.Action.Loop = clip.Loop;
            if (isPicked) active = a;
            int last = lasts[a];
            foreach (var node in nodes)
            {
                job.Check();
                if (node.Curves.GetValueOrDefault(a) is not { } c) continue;
                var o = node.Object!;
                if (c.Position is { } position)
                {
                    SetCurve(o, AnimProperty.PositionX, position[0].Scale(ppu), fps, last);
                    SetCurve(o, AnimProperty.PositionY, position[1].Scale(-ppu), fps, last);
                    SetCurve(o, AnimProperty.PositionZ, position[2].Scale(-ppu), fps, last);
                }
                if (c.Scale is { } scale)
                {
                    SetCurve(o, AnimProperty.ScaleX, scale[0], fps, last);
                    SetCurve(o, AnimProperty.ScaleY, scale[1], fps, last);
                }
                UnityRotation(o, c, fps, last);
                if (c.Active is { } on)
                {
                    var keys = StepKeys(StepFrames(on, fps, last), f => on.Value(f / fps) >= 0.5 ? 1 : 0);
                    if (keys.Count > 1 || keys[0].Value != (o.Visible ? 1 : 0))
                    {
                        var track = new AnimTrack();
                        foreach (var (frame, value) in keys) track.Set(new AnimKey(frame, value, AnimEase.Step));
                        o.Tracks[AnimProperty.Active] = track;
                    }
                }
                if (node.Renderer is not { } r) continue;
                // 알파는 우선 Unity 값 그대로(아래에서 부모 알파로 나눔)
                if (c.Alpha is { Times.Count: > 0 } alpha) SetTrack(o, AnimProperty.Opacity, AnimEngineCurves.ToTrack(alpha, fps, last));
                if (c.Sprites is null && c.Enabled is null) continue;
                var spriteKeys = c.Sprites?.Select(k => (Frame: FrameFrom(k.Time, fps), k.Sprite)).ToList();
                int FrameAt(int f)
                {
                    var sprite = r.Sprite;
                    if (spriteKeys is { Count: > 0 })
                    {
                        sprite = spriteKeys[0].Sprite;
                        foreach (var k in spriteKeys)
                        {
                            if (k.Frame > f) break;
                            sprite = k.Sprite;
                        }
                    }
                    return UnityFrame(node, sprite, c.Enabled is null ? r.Enabled : c.Enabled.Value(f / fps) >= 0.5);
                }
                var frames = (spriteKeys?.Select(k => k.Frame) ?? []).Concat(c.Enabled is null ? [] : StepFrames(c.Enabled, fps, last)).Where(f => f <= last).ToList();
                // 클립의 마지막 스프라이트 키는 그림이 그대로여도 둔다(클립 길이가 거기서 나옴)
                int keep = spriteKeys is { Count: > 0 } ? Math.Min(spriteKeys[^1].Frame, last) : -1;
                var pictures = StepKeys(frames.Append(keep).Where(f => f >= 0), FrameAt, keep);
                if (pictures.Count == 1 && pictures[0].Value == o.BaseClip.From) continue;
                var swap = new AnimTrack();
                foreach (var (frame, value) in pictures) swap.Set(new AnimKey(frame, 0, AnimEase.Linear, new AnimClip(AnimClipKind.Frame, From: value)));
                o.Tracks[AnimProperty.Clip] = swap;
            }

            // 알파 → 불투명도: 자식부터(부모의 Unity 알파가 아직 그대로일 때) 가장 가까운 그림 있는 조상의 알파로 나눈다
            for (int i = nodes.Count - 1; i >= 0; i--)
            {
                var node = nodes[i];
                if (node.Renderer is null) continue;
                var o = node.Object!;
                var above = PictureAncestor(node)?.Object;
                var own = o.TrackOf(AnimProperty.Opacity);
                var parentTrack = above?.TrackOf(AnimProperty.Opacity);
                if (above is not null && (own is not null || parentTrack is not null))
                {
                    double Raw(AnimObject x, int f) => Math.Clamp(x.Evaluate(AnimProperty.Opacity, f), 0, 1);
                    if (parentTrack is null || AnimCurves.IsConstant(parentTrack))
                    {
                        double k = Raw(above, 0);
                        var divided = new AnimTrack();
                        if (k > 1e-6 && own is not null)
                            foreach (var key in own.Keys) divided.Set(key with { Value = AnimEngineCurves.Clean(key.Value / k) });
                        else if (k > 1e-6) divided.Set(new AnimKey(0, AnimEngineCurves.Clean(Raw(o, 0) / k)));
                        own = divided;
                    }
                    else
                    {
                        double held = 1;
                        own = AnimEngineCurves.Sampled(f => Raw(above, f) > 1e-6 ? held = Math.Min(1, Raw(o, f) / Raw(above, f)) : held, Math.Max(last, 1));
                    }
                }
                o.Tracks.Remove(AnimProperty.Opacity);
                if (own is not null) SetTrack(o, AnimProperty.Opacity, AnimEngineCurves.Trim(own, opacity[node]));
            }
            HoldLength(scene, lengths[a], nodes.FirstOrDefault()?.Object);
            UnityMarkers(scene, a, clip, fps, lasts[a], receiverNames, assets, job);
        }
        foreach (var (node, value) in opacity) SetBase(node.Object!, AnimProperty.Opacity, value);
        if (clips.Count == 0) job.Warn(CoreStrings.EngineImport_Warning_NoAnimations);
        scene.SelectAction(0);

        // 그리는 차례: Unity는 정렬 레이어 → 정렬 순서 → 카메라에서 먼 것부터(같으면 계층 차례로 봄)
        var tree = scene.Tree().Select((t, i) => (t.Object, i)).ToDictionary(x => x.Object, x => x.i);
        MatchDrawOrder(scene, [.. nodes.Where(n => n.Renderer is not null)
            .OrderBy(n => n.Renderer!.Layer).ThenBy(n => n.Renderer!.Order)
            .ThenBy(n => Vector3.Transform(new Vector3(n.Object!.PivotX, n.Object.PivotY, 0), scene.WorldMatrix(n.Object, 0)).Z)
            .ThenBy(n => tree[n.Object!]).Select(n => n.Object!)]);
        scene.SelectAction(Math.Clamp(active, 0, scene.Actions.Count - 1));
        return scene;
    }

    /// <summary>오브젝트가 그 스프라이트를 보일 때의 그림 프레임 번호(렌더러가 꺼졌거나 스프라이트가 없으면 빈 프레임).</summary>
    private static int UnityFrame(UnityNode node, UnitySprite? sprite, bool enabled)
        => enabled && sprite is not null && node.Frames.TryGetValue(sprite, out int index) ? index : Math.Max(0, node.Blank);

    /// <summary>끊어 바뀌는 곡선의 값이 바뀔 수 있는 프레임: 모두 상수 탄젠트면 키 프레임, 아니면(이어지는 곡선을 문턱으로 자름) 모든 프레임.</summary>
    private static IEnumerable<int> StepFrames(BezierCurve curve, double fps, int last)
    {
        bool steps = true;
        for (int i = 0; i < curve.Keys.Count - 1 && steps; i++) steps = curve.Holds(i) || curve.Keys[i].Value == curve.Keys[i + 1].Value;
        return steps ? curve.Times.Select(t => FrameFrom(t, fps)).Where(f => f <= last) : Enumerable.Range(0, last + 1);
    }

    /// <summary>Animator 오브젝트 기준 경로(<c>자식/손자</c>, 빈 글 = 자신)의 오브젝트. 건너뛴 프리팹 아래면 <paramref name="skipped"/>.</summary>
    private static UnityNode? ResolveUnityPath(UnityNode from, string path, bool create, out bool skipped)
    {
        skipped = false;
        var node = from;
        if (path.Length == 0) return node;
        int depth = 0;
        foreach (var name in path.Split('/'))
        {
            var child = node.Children.FirstOrDefault(c => c.Name == name);
            if (child is null)
            {
                if (node.Nested.Contains(name))
                {
                    skipped = true;
                    return null;
                }
                if (!create || ++depth > MaxDepth) return null;
                child = new UnityNode { Name = name, Parent = node };
                node.Children.Add(child);
            }
            node = child;
        }
        return node;
    }

    /// <summary>
    /// 내보낼 때 원본 스프라이트의 피벗을 맞추려고 그림만 옮겨 단 자식(<see cref="AnimEngineExport.RendererChildName"/> — 맨 앞 자식, 자기 자식·회전·크기·곡선 없음)을
    /// 부모에 도로 합친다(부모가 그 그림을 갖고, 옮긴 만큼은 피벗에).
    /// </summary>
    private static void CollapseRendererChildren(UnityNode node)
    {
        foreach (var c in node.Children.ToList()) CollapseRendererChildren(c);
        if (node.Renderer is not null || node.Children.Count == 0) return;
        var child = node.Children[0];
        bool named = child.Name == AnimEngineExport.RendererChildName
                     || (child.Name.StartsWith(AnimEngineExport.RendererChildName + "_", StringComparison.Ordinal) && child.Name[(AnimEngineExport.RendererChildName.Length + 1)..].All(char.IsAsciiDigit));
        if (!named || child.Renderer is null || child.Children.Count > 0 || child.Nested.Count > 0 || child.HasAnimator || !child.Active
            || Math.Abs(Quaternion.Dot(child.Rotation, Quaternion.Identity)) < 1 - 1e-6f || Vector3.Distance(child.Scale, Vector3.One) > 1e-5f || Math.Abs(child.Position.Z) > 1e-6f
            || child.Curves.Values.Any(c => c.HasTransform || c.Active is not null)) return;
        node.Renderer = child.Renderer;
        node.ShiftX = child.Position.X;
        node.ShiftY = child.Position.Y;
        foreach (var (action, c) in child.Curves)
        {
            var mine = node.Of(action);
            (mine.Alpha, mine.Enabled, mine.Sprites) = (c.Alpha, c.Enabled, c.Sprites);
        }
        node.Children.RemoveAt(0);
    }

    /// <summary>
    /// Unity의 알파는 부모를 따르지 않는다. 자식 그림의 알파가 조상 그림의 알파보다 큰 때가 있으면(우리 불투명도는 부모 것을 곱해 그렇게 될 수 없음)
    /// 그 조상의 그림을 맨 앞 자식 오브젝트로 떼어 낸다(조상은 그림 없는 오브젝트가 되어 불투명도가 자식에 닿지 않음). 더 뗄 것이 없을 때까지 되풀이.
    /// </summary>
    private static void SplitUninheritedAlpha(UnityNode root, int actions, IReadOnlyList<int> lasts, Func<UnityNode, int, int, double> alphaAt)
    {
        bool Plain(UnityNode n) => n.Renderer!.Alpha >= 1 - 1e-6 && n.Curves.Values.All(c => c.Alpha is null);
        bool Fits(UnityNode child, UnityNode above)
        {
            if (Plain(above)) return true;
            if (child.Renderer!.Alpha > above.Renderer!.Alpha + 1e-4) return false;
            for (int a = 0; a < actions; a++)
            {
                if (child.Curves.GetValueOrDefault(a)?.Alpha is null && above.Curves.GetValueOrDefault(a)?.Alpha is null) continue;
                for (int f = 0; f <= lasts[a]; f++)
                    if (alphaAt(child, a, f) > alphaAt(above, a, f) + 1e-4) return false;
            }
            return true;
        }
        // 그 오브젝트 아래에서 그림 있는 조상이 그 오브젝트인 것들
        static IEnumerable<UnityNode> Under(UnityNode node)
        {
            foreach (var c in node.Children)
            {
                if (c.Renderer is not null) yield return c;
                else
                    foreach (var d in Under(c)) yield return d;
            }
        }
        for (bool again = true; again;)
        {
            again = false;
            foreach (var node in root.SelfAndDescendants().ToList())
            {
                if (node.Renderer is null || Under(node).All(child => Fits(child, node))) continue;
                var used = new HashSet<string>(node.Children.Select(c => c.Name), StringComparer.Ordinal);
                var picture = new UnityNode
                {
                    Name = ProjectExport.Unique(used, AnimEngineExport.RendererChildName),
                    Parent = node,
                    Renderer = node.Renderer,
                    Position = new Vector3((float)node.ShiftX, (float)node.ShiftY, 0),
                };
                foreach (var (action, c) in node.Curves)
                {
                    if (c.Alpha is null && c.Enabled is null && c.Sprites is null) continue;
                    var moved = picture.Of(action);
                    (moved.Alpha, moved.Enabled, moved.Sprites) = (c.Alpha, c.Enabled, c.Sprites);
                    (c.Alpha, c.Enabled, c.Sprites) = (null, null, null);
                }
                node.Renderer = null;
                node.ShiftX = node.ShiftY = 0;
                node.Children.Insert(0, picture);
                again = true;
            }
        }
    }

    /// <summary>
    /// Unity 회전(쿼터니언) → 우리 회전(도, X → Y → Z). 인스펙터 각(<paramref name="hint"/>)이 같은 회전이면 그 값을 쓴다(한 바퀴 넘는 각도 그대로).
    /// </summary>
    private static Vector3 UnityEuler(Quaternion rotation, Vector3 hint)
    {
        var ours = new Quaternion(rotation.X, -rotation.Y, -rotation.Z, rotation.W);
        var hinted = new Vector3(hint.X, -hint.Y, -hint.Z);
        if (float.IsFinite(hinted.LengthSquared())
            && Math.Abs(Quaternion.Dot(Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(Turn(0, hinted.X, hinted.Y, hinted.Z))), ours)) > 1 - 1e-5f)
            return hinted;
        return EulerOf(ours);
    }

    /// <summary>
    /// 오일러 각(우리 부호, 도)의 회전 행렬. <paramref name="order"/>는 Unity RotationOrder(도는 차례: 0 XYZ, 1 XZY, 2 YZX, 3 YXZ, 4 ZXY, 5 ZYX).
    /// </summary>
    private static Matrix4x4 Turn(int order, double x, double y, double z)
    {
        const double Deg = Math.PI / 180;
        Matrix4x4 rx = Matrix4x4.CreateRotationX((float)(x * Deg)), ry = Matrix4x4.CreateRotationY((float)(y * Deg)), rz = Matrix4x4.CreateRotationZ((float)(z * Deg));
        return order switch
        {
            1 => rx * rz * ry,
            2 => ry * rz * rx,
            3 => ry * rx * rz,
            4 => rz * rx * ry,
            5 => rz * ry * rx,
            _ => rx * ry * rz,
        };
    }

    /// <summary>
    /// 회전 곡선 → 회전 X·Y·Z 키. 오일러 곡선이 우리 차례(X → Y → Z)이거나 한 축만 돌면 성분 곡선 그대로(y·z 부호만 뒤집음),
    /// 다른 차례로 여러 축이 돌거나 쿼터니언 곡선이면 프레임마다 회전을 우리 각으로 풀어 직선으로 잇는다.
    /// </summary>
    private static void UnityRotation(AnimObject o, UnityCurves c, double fps, int last)
    {
        if (c.Euler is null && c.Quaternion is null) return;
        if (c.Euler is { } euler && (c.RotationOrder == 0 || euler.Count(e => !e.IsFlat || e.Value(0) != 0) <= 1))
        {
            SetCurve(o, AnimProperty.RotationX, euler[0], fps, last);
            SetCurve(o, AnimProperty.RotationY, euler[1].Scale(-1), fps, last);
            SetCurve(o, AnimProperty.RotationZ, euler[2].Scale(-1), fps, last);
            return;
        }
        var angles = new Vector3[last + 1];
        var previous = new Vector3(o.BaseValue(AnimProperty.RotationX), o.BaseValue(AnimProperty.RotationY), o.BaseValue(AnimProperty.RotationZ));
        for (int f = 0; f <= last; f++)
        {
            double t = f / fps;
            Vector3 now;
            if (c.Euler is { } e) now = AnimScene.Euler(Turn(c.RotationOrder, e[0].Value(t), -e[1].Value(t), -e[2].Value(t)));
            else
            {
                var q = c.Quaternion!;
                var rotation = new Quaternion((float)q[0].Value(t), (float)-q[1].Value(t), (float)-q[2].Value(t), (float)q[3].Value(t));
                now = rotation.LengthSquared() > 1e-12f ? EulerOf(rotation) : previous;
            }
            previous = angles[f] = new Vector3((float)Unwrap(now.X, previous.X), (float)Unwrap(now.Y, previous.Y), (float)Unwrap(now.Z, previous.Z));
        }
        SetTrack(o, AnimProperty.RotationX, AnimEngineCurves.Trim(AnimEngineCurves.Sampled(f => angles[f].X, last), o.BaseValue(AnimProperty.RotationX)));
        SetTrack(o, AnimProperty.RotationY, AnimEngineCurves.Trim(AnimEngineCurves.Sampled(f => angles[f].Y, last), o.BaseValue(AnimProperty.RotationY)));
        SetTrack(o, AnimProperty.RotationZ, AnimEngineCurves.Trim(AnimEngineCurves.Sampled(f => angles[f].Z, last), o.BaseValue(AnimProperty.RotationZ)));
    }
}
