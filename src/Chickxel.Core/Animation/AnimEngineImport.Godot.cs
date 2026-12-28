using System.Globalization;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

// Godot 4 씬(.tscn): 노드(Node2D·Sprite2D·AnimatedSprite2D …) → 오브젝트와 처음 값, AnimationPlayer의 Animation마다 애니메이션, 트랙 → 키.
// Godot 2D는 우리와 같은 픽셀 단위·y 아래·시계 방향 + 회전이라 라디안 → 도만 바꾼다(AnimEngineExport.Godot.cs의 반대). modulate의 알파와 visible은 우리처럼 자식에 닿는다.
// z_index(부모 것에 더함 — z_as_relative)는 위치 Z로 옮긴다(정사영에서는 그리는 차례만 정함). AnimationPlayer는 트랙이 없는 값을 건드리지 않지만
// 우리는 키가 없으면 기본값(노드 값)이라, 애니메이션마다 값이 남는 씬(앞 애니메이션이 바꾼 값을 뒤 애니메이션이 그대로 쓰는 것)은 노드 값으로 보인다.
public static partial class AnimEngineImport
{
    private const double RadToDeg = 180 / Math.PI;

    /// <summary>글 리소스 파일 하나: 바깥 리소스(id → 종류·파일), 안 리소스(id → 구획), 노드 구획들, <c>[resource]</c> 구획.</summary>
    private sealed class GodotFile(string path)
    {
        public string Path { get; } = path;
        public Dictionary<string, (string Type, string? File)> External { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, GodotSection> Internal { get; } = new(StringComparer.Ordinal);
        public List<GodotSection> Nodes { get; } = [];
        public GodotSection? Resource { get; set; }
    }

    private sealed class GodotTrack
    {
        public string Type = "value";
        public int Interpolation = 1, Update;
        public bool LoopWrap = true;
        public double[] Times = [];
        public double[] Transitions = [];
        public IReadOnlyList<GodotValue> Values = [];
        /// <summary>베지어 트랙의 점(키마다 값, 들어오는 핸들 x·y, 나가는 핸들 x·y).</summary>
        public double[] Points = [];
    }

    private sealed class GodotAnimation
    {
        public string Name = "";
        public double Length = 1, Step;
        public bool Loop;
        /// <summary>
        /// 치킥셀이 내보낸 씬인지: transition −2는 내보낼 때 "천천히 시작해 천천히 멈춤"(<see cref="AnimEase.EaseInOut"/>)을 가장 가까운 Godot 모양으로 적은 것이라
        /// 그 모양으로 되돌린다(Godot가 그리는 것과 값 차의 3.7%까지 다름 — 다시 내보내면 같은 파일). 다른 씬의 −2는 Godot 모양 그대로.
        /// </summary>
        public bool FromChickxel;
        /// <summary>(노드 경로, 속성 경로, 트랙) — 파일 차례.</summary>
        public readonly List<(string Node, string Property, GodotTrack Track)> Tracks = [];
    }

    private sealed class GodotNode(string name, string type, GodotSection section)
    {
        public string Name { get; } = name;
        public string Type { get; } = type;
        public GodotSection Section { get; } = section;
        public GodotNode? Parent;
        /// <summary>맨 위 노드에서 몇 단계 아래인지.</summary>
        public int Depth;
        public readonly List<GodotNode> Children = [];
        /// <summary>다른 씬을 넣은 노드(VFX 등 — 건너뜀).</summary>
        public bool Instance;
        public AnimObject? Object;
        /// <summary>애니메이션 번호 → 속성 경로 → 트랙.</summary>
        public readonly Dictionary<int, Dictionary<string, GodotTrack>> Tracks = [];
        public readonly List<Look?> Looks = [];
        public readonly Dictionary<string, int> LookIndex = new(StringComparer.Ordinal);
        /// <summary>애니메이션 번호 → 그림이 바뀌는 프레임과 모습 번호.</summary>
        public readonly Dictionary<int, List<(int Frame, int Value)>> Pictures = [];
        public int BaseLook;
        public GodotFrames? Frames;

        public bool IsSprite => Type is "Sprite2D" or "AnimatedSprite2D";
        public GodotValue? this[string property] => Section[property];
        public double Number(string property, double fallback = 0) => Section[property]?.AsNumber(fallback) ?? fallback;
        public bool Flag(string property, bool fallback = false) => Section[property]?.AsBool(fallback) ?? fallback;
        public GodotTrack? Track(int action, string property) => Tracks.GetValueOrDefault(action)?.GetValueOrDefault(property);

        public IEnumerable<GodotNode> SelfAndDescendants()
        {
            yield return this;
            foreach (var c in Children)
                foreach (var d in c.SelfAndDescendants()) yield return d;
        }
    }

    /// <summary>AnimatedSprite2D의 SpriteFrames: 애니메이션마다 이름·프레임 범위(모든 애니메이션의 프레임을 이어 붙인 번호)·되풀이, 프레임마다 텍스처와 길이(ms).</summary>
    private sealed class GodotFrames
    {
        public readonly List<(string Name, int From, int Count, bool Loop)> Animations = [];
        public readonly List<(GodotFile File, GodotValue Texture, int Ms)> Frames = [];
    }

    // ───────────── 파일 ─────────────

    /// <summary><c>project.godot</c>이 있는 폴더(위로 찾음 — 없으면 씬 파일의 폴더). <c>res://</c> 경로의 뿌리이고, 읽는 파일은 모두 이 안이다.</summary>
    private static string GodotRoot(string scene)
    {
        var folder = Path.GetDirectoryName(scene)!;
        for (var dir = new DirectoryInfo(folder); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "project.godot"))) return dir.FullName;
        return folder;
    }

    private static GodotFile ReadGodotFile(string path, string root, Job job)
    {
        var sections = GodotText.Parse(ReadText(path));
        var head = sections.FirstOrDefault();
        if (head is null || head.Tag is not ("gd_scene" or "gd_resource"))
            throw new InvalidDataException(CoreStrings.FormatEngineImport_GodotNotScene(name: Path.GetFileName(path)));
        if (head.Attributes.GetValueOrDefault("format")?.AsNumber() is not >= 3)
            throw new InvalidDataException(CoreStrings.FormatEngineImport_GodotOldFormat(name: Path.GetFileName(path)));
        var file = new GodotFile(path);
        foreach (var s in sections)
            switch (s.Tag)
            {
                case "ext_resource" when IdOf(s) is { } id:
                    file.External[id] = (s.Attribute("type") ?? "", GodotPathOf(s.Attribute("path"), path, root, job));
                    break;
                case "sub_resource" when IdOf(s) is { } id:
                    file.Internal[id] = s;
                    break;
                case "node":
                    if (file.Nodes.Count >= MaxNodes) throw new InvalidDataException(CoreStrings.EngineImport_TooManyObjects);
                    file.Nodes.Add(s);
                    break;
                case "resource":
                    file.Resource = s;
                    break;
            }
        return file;

        static string? IdOf(GodotSection s) => s.Attributes.GetValueOrDefault("id") is { } v
            ? v.Kind == GodotKind.Number ? v.Number.ToString(CultureInfo.InvariantCulture) : v.AsString()
            : null;
    }

    /// <summary>리소스 경로 → 파일(<c>res://</c>는 프로젝트 뿌리 기준, 그 밖에는 가리킨 파일 기준). 뿌리 밖이면 알리고 null.</summary>
    private static string? GodotPathOf(string? resource, string from, string root, Job job)
    {
        if (string.IsNullOrEmpty(resource)) return null;
        string full;
        try
        {
            full = resource.StartsWith("res://", StringComparison.Ordinal)
                ? Path.GetFullPath(Path.Combine(root, resource[6..]))
                : resource.Contains("://", StringComparison.Ordinal) ? "" : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(from)!, resource));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            full = "";
        }
        if (full.Length > 0 && IsInside(root, full)) return full;
        job.Warn(CoreStrings.FormatEngineImport_Warning_OutsideProject(path: resource));
        return null;
    }

    /// <summary>참조 값(<c>ExtResource("id")</c>·<c>SubResource("id")</c>)의 id.</summary>
    private static string? GodotRef(GodotValue? value, string kind)
        => value is not null && value.IsCall(kind) && value.Items.Count == 1
            ? value.Items[0].Kind == GodotKind.Number ? value.Items[0].Number.ToString(CultureInfo.InvariantCulture) : value.Items[0].AsString()
            : null;

    // ───────────── 텍스처 ─────────────

    /// <summary>씬 하나를 여는 동안의 리소스: 읽어 둔 글 리소스 파일(<c>.tres</c>)과 텍스처 값 → 그림.</summary>
    private sealed class GodotResources(string root, Job job)
    {
        private readonly Dictionary<string, GodotFile?> _files = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<(GodotFile, string), PixelImage?> _images = [];

        public GodotFile? File(string path)
        {
            if (_files.TryGetValue(path, out var known)) return known;
            GodotFile? file = null;
            try { file = ReadGodotFile(path, root, job); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                job.Warn(CoreStrings.FormatEngineImport_Warning_TextureUnreadable(name: Path.GetFileName(path)));
            }
            return _files[path] = file;
        }

        /// <summary>텍스처 값의 그림: 그림 파일, AtlasTexture(칸 — margin이 있으면 그만큼 투명 여백). 텍스처가 없으면(null) 알림 없이 null.</summary>
        public PixelImage? Image(GodotFile file, GodotValue? texture, int depth = 0)
        {
            if (texture is null || texture.Kind == GodotKind.Null) return null;
            var key = (file, texture.Source);
            if (_images.TryGetValue(key, out var known)) return known;
            return _images[key] = Load(file, texture, depth);
        }

        private PixelImage? Load(GodotFile file, GodotValue texture, int depth)
        {
            if (depth > 8) return null;
            if (GodotRef(texture, "ExtResource") is { } ext)
            {
                if (!file.External.TryGetValue(ext, out var resource) || resource.File is null) return null;
                var extension = Path.GetExtension(resource.File);
                if (!extension.Equals(".tres", StringComparison.OrdinalIgnoreCase)) return job.Texture(resource.File);
                // 글 리소스로 따로 저장한 텍스처(AtlasTexture)
                return File(resource.File) is { Resource: { } main } other ? Atlas(other, main, resource.Type, depth) : null;
            }
            if (GodotRef(texture, "SubResource") is { } sub && file.Internal.TryGetValue(sub, out var section)) return Atlas(file, section, section.Attribute("type") ?? "", depth);
            job.Warn(CoreStrings.FormatEngineImport_Warning_Texture(type: texture.Source.Length > 40 ? texture.Source[..40] : texture.Source));
            return null;
        }

        private PixelImage? Atlas(GodotFile file, GodotSection section, string type, int depth)
        {
            if (type != "AtlasTexture")
            {
                job.Warn(CoreStrings.FormatEngineImport_Warning_Texture(type: type));
                return null;
            }
            if (Image(file, section["atlas"], depth + 1) is not { } atlas) return null;
            var image = atlas;
            if (section["region"] is { } region && region.IsCall("Rect2") && region.Arg(2) >= 1 && region.Arg(3) >= 1)
            {
                if (Cut(atlas, region.Arg(0), region.Arg(1), region.Arg(2), region.Arg(3)) is not { } cut) return null;
                image = cut;
            }
            if (section["margin"] is { } margin && margin.IsCall("Rect2") && (margin.Arg(0) != 0 || margin.Arg(1) != 0 || margin.Arg(2) != 0 || margin.Arg(3) != 0))
            {
                long x = (long)Math.Round(margin.Arg(0)), y = (long)Math.Round(margin.Arg(1));
                long w = image.Width + (long)Math.Round(margin.Arg(2)), h = image.Height + (long)Math.Round(margin.Arg(3));
                if (x < 0 || y < 0 || w < x + image.Width || h < y + image.Height || w > PixelImage.MaxSize || h > PixelImage.MaxSize) return image;
                job.CountPicture(w, h);
                var padded = new PixelImage((int)w, (int)h);
                padded.Blit(image, (int)x, (int)y);
                image = padded;
            }
            return image;
        }

        /// <summary>그림의 사각형(그림 안으로 자름 — 남는 것이 없으면 null).</summary>
        public PixelImage? Cut(PixelImage image, double x, double y, double width, double height)
        {
            if (!double.IsFinite(x + y + width + height)) return null;
            var wanted = new System.Drawing.Rectangle((int)Math.Clamp(Math.Round(x), -PixelImage.MaxSize, PixelImage.MaxSize), (int)Math.Clamp(Math.Round(y), -PixelImage.MaxSize, PixelImage.MaxSize),
                (int)Math.Clamp(Math.Round(width), 0, PixelImage.MaxSize), (int)Math.Clamp(Math.Round(height), 0, PixelImage.MaxSize));
            var inside = System.Drawing.Rectangle.Intersect(wanted, image.Bounds);
            if (inside.Width < 1 || inside.Height < 1) return null;
            if (inside == image.Bounds) return image;
            job.CountPicture(inside.Width, inside.Height);
            return image.Crop(inside);
        }
    }

    // ───────────── 애니메이션 리소스 ─────────────

    private static double[] GodotNumbers(GodotValue? value)
        => value is { Kind: GodotKind.Call or GodotKind.Array } ? [.. value.Items.Select(v => v.AsNumber())] : [];

    private static GodotAnimation ReadGodotAnimation(GodotSection section, string name, Job job)
    {
        var animation = new GodotAnimation
        {
            Name = name,
            Length = section["length"]?.AsNumber(1) ?? 1,
            Step = section["step"]?.AsNumber() ?? 0,
            Loop = (section["loop_mode"]?.AsNumber() ?? 0) != 0,
        };
        if (!(animation.Length > 0) || !double.IsFinite(animation.Length)) animation.Length = 1;
        // tracks/번호/항목
        var fields = new SortedDictionary<int, Dictionary<string, GodotValue>>();
        foreach (var (key, value) in section.Properties)
        {
            var parts = key.Split('/');
            if (parts.Length != 3 || parts[0] != "tracks" || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int index)) continue;
            if (!fields.TryGetValue(index, out var track)) fields[index] = track = new(StringComparer.Ordinal);
            track[parts[2]] = value;
        }
        int keyCount = 0;
        foreach (var f in fields.Values)
        {
            job.Check();
            if (f.GetValueOrDefault("enabled")?.AsBool(true) == false) continue;
            string path = f.GetValueOrDefault("path")?.AsString() ?? "";
            int colon = path.IndexOf(':');
            var keys = f.GetValueOrDefault("keys");
            var track = new GodotTrack
            {
                Type = f.GetValueOrDefault("type")?.AsString() ?? "value",
                Interpolation = (int)(f.GetValueOrDefault("interp")?.AsNumber(1) ?? 1),
                LoopWrap = f.GetValueOrDefault("loop_wrap")?.AsBool(true) ?? true,
                Update = (int)(keys?["update"]?.AsNumber() ?? 0),
                Times = GodotNumbers(keys?["times"]),
                Transitions = GodotNumbers(keys?["transitions"]),
                // 오디오 트랙은 키 값이 clips(키마다 stream·offset)
                Values = (keys?["values"] ?? keys?["clips"]) is { Kind: GodotKind.Array } values ? values.Items : [],
                Points = GodotNumbers(keys?["points"]),
            };
            int count = track.Type == "bezier" ? Math.Min(track.Times.Length, track.Points.Length / 5) : Math.Min(track.Times.Length, track.Values.Count);
            if ((keyCount += count) > MaxKeys) throw new InvalidDataException(CoreStrings.FormatEngineImport_TooManyKeys(name: name));
            // 시각 차례가 아니거나 수가 아닌 키가 있는 트랙은 읽지 않는다
            bool ordered = count > 0;
            for (int i = 0; i < count && ordered; i++) ordered = double.IsFinite(track.Times[i]) && (i == 0 || track.Times[i] >= track.Times[i - 1]);
            if (!ordered) continue;
            track.Times = track.Times[..count];
            if (track.Transitions.Length < count) track.Transitions = [.. track.Transitions, .. Enumerable.Repeat(1.0, count - track.Transitions.Length)];
            animation.Tracks.Add((colon < 0 ? path : path[..colon], colon < 0 ? "" : path[(colon + 1)..], track));
        }
        return animation;
    }

    /// <summary>Godot <c>ease(x, c)</c>(트랙 키의 transition).</summary>
    private static double GodotEase(double x, double c)
    {
        x = Math.Clamp(x, 0, 1);
        if (c > 0) return c < 1 ? 1 - Math.Pow(1 - x, 1 / c) : Math.Pow(x, c);
        if (c < 0) return x < 0.5 ? Math.Pow(x * 2, -c) * 0.5 : (1 - Math.Pow(1 - (x - 0.5) * 2, -c)) * 0.5 + 0.5;
        return 0;
    }

    /// <summary>Godot <c>cubic_interpolate_in_time</c>(3차 보간 트랙 — 앞뒤 키와 그 시각 차를 씀).</summary>
    private static double GodotCubic(double from, double to, double pre, double post, double weight, double toT, double preT, double postT)
    {
        static double Lerp(double a, double b, double t) => a + (b - a) * t;
        double t = Lerp(0, toT, weight);
        double a1 = Lerp(pre, from, preT == 0 ? 0 : (t - preT) / -preT);
        double a2 = Lerp(from, to, toT == 0 ? 0.5 : t / toT);
        double a3 = Lerp(to, post, postT - toT == 0 ? 1 : (t - toT) / (postT - toT));
        double b1 = Lerp(a1, a2, toT - preT == 0 ? 0 : (t - preT) / (toT - preT));
        double b2 = Lerp(a2, a3, postT == 0 ? 1 : t / postT);
        return Lerp(b1, b2, toT == 0 ? 0.5 : t / toT);
    }

    /// <summary>
    /// 트랙의 성분 하나를 시간의 함수로: 베지어 트랙은 핸들 그대로, 값 트랙은 키 사이를 transition(<see cref="GodotEase"/>)과 보간 방식(가장 가까운 키·직선·3차)으로 잇는다.
    /// 끊어 바꾸는 트랙(update = 불연속, 보간 = 가장 가까운 키)은 다음 키까지 그대로 — 첫 키 앞은 <paramref name="before"/>(노드 값). 되풀이하는 애니메이션의
    /// 이어지는 트랙(loop_wrap)은 마지막 키에서 첫 키로 이어 간다.
    /// </summary>
    private static EngineCurve GodotCurve(GodotTrack track, Func<GodotValue, double> pick, GodotAnimation animation, double before, double scale = 1)
    {
        var times = track.Times;
        int n = times.Length;
        if (track.Type == "bezier")
        {
            var keys = new List<EngineKey>(n);
            for (int i = 0; i < n; i++)
            {
                double value = track.Points[i * 5], inX = track.Points[i * 5 + 1], inY = track.Points[i * 5 + 2], outX = track.Points[i * 5 + 3], outY = track.Points[i * 5 + 4];
                double previous = i > 0 ? times[i] - times[i - 1] : 0, next = i < n - 1 ? times[i + 1] - times[i] : 0;
                // 핸들: 키에서 떨어진 (시간, 값) — 기울기 = 값 ÷ 시간, 길이 = 시간 ÷ 옆 키까지
                keys.Add(new EngineKey(times[i], value * scale, inX < -1e-9 ? inY / inX * scale : 0, outX > 1e-9 ? outY / outX * scale : 0,
                    previous > 0 ? Math.Clamp(-inX / previous, 0, 1) : AnimShape.DefaultWeight, next > 0 ? Math.Clamp(outX / next, 0, 1) : AnimShape.DefaultWeight));
            }
            return new BezierCurve(keys);
        }
        var values = new double[n];
        for (int i = 0; i < n; i++) values[i] = pick(track.Values[i]) * scale;
        before *= scale;
        bool same = values.All(v => v == values[0]);
        double length = animation.Length;
        int Index(double time)
        {
            int i = Array.BinarySearch(times, time);
            if (i < 0) return ~i - 1;
            // 같은 시각의 키가 여럿이면 뒤 것
            while (i < n - 1 && times[i + 1] <= time) i++;
            return i;
        }
        if (track.Update == 1 || track.Interpolation == 0)
        {
            double first = animation.Loop ? values[n - 1] : before;
            return new FunctionCurve([.. times.Prepend(0).Distinct()], time => Index(time + 1e-9) is >= 0 and var i ? values[i] : first, same && (first == values[0] || times[0] <= 0));
        }
        bool wrap = animation.Loop && track.LoopWrap && n > 1;
        double[] transitions = track.Transitions;
        int interpolation = track.Interpolation;
        bool smooth = animation.FromChickxel && interpolation == 1;
        double Value(double time)
        {
            if (n == 1) return values[0];
            int index = Index(time), a, b;
            double ta, tb;
            if (index < 0)
            {
                if (!wrap) return values[0];
                (a, b, ta, tb) = (n - 1, 0, times[n - 1] - length, times[0]);
            }
            else if (index == n - 1)
            {
                if (!wrap) return values[n - 1];
                (a, b, ta, tb) = (n - 1, 0, times[n - 1], times[0] + length);
            }
            else (a, b, ta, tb) = (index, index + 1, times[index], times[index + 1]);
            double span = tb - ta, x = span > 1e-12 ? (time - ta) / span : 0;
            double c = smooth && transitions[a] == -2 ? AnimTrack.Ease(AnimEase.EaseInOut, Math.Clamp(x, 0, 1)) : GodotEase(x, transitions[a]);
            switch (interpolation)
            {
                case 2 or 4:
                {
                    int pre = a - 1, post = b + 1;
                    if (pre < 0) pre = wrap ? n - 1 : 0;
                    if (post >= n) post = wrap ? 0 : b;
                    double preT = times[pre] - times[a], toT = times[b] - times[a], postT = times[post] - times[a];
                    if (wrap)
                    {
                        if (pre > a) preT -= length;
                        if (b < a) toT += length;
                        if (b > post) postT += length;
                    }
                    return GodotCubic(values[a], values[b], values[pre], values[post], c, toT, preT, postT);
                }
                // 각 보간: 가까운 쪽으로 돎
                case 3:
                {
                    double turn = Math.IEEERemainder(values[b] - values[a], 2 * Math.PI * Math.Abs(scale));
                    return values[a] + turn * c;
                }
                default:
                    return values[a] + (values[b] - values[a]) * c;
            }
        }
        IReadOnlyList<double> keyTimes = wrap ? [.. times.Prepend(0).Append(length).Distinct().Order()] : times;
        return new FunctionCurve(keyTimes, Value, same);
    }

    /// <summary>끊어 바꾸는 값(텍스처·보임·프레임 번호)의 그 시각 값: 그 시각까지의 마지막 키(첫 키 앞은 되풀이하면 마지막 키, 아니면 <paramref name="before"/>).</summary>
    private static GodotValue? GodotStep(GodotTrack track, double time, bool loop, GodotValue? before)
    {
        GodotValue? value = loop && track.Values.Count > 0 ? track.Values[Math.Min(track.Values.Count, track.Times.Length) - 1] : before;
        for (int i = 0; i < track.Times.Length && track.Times[i] <= time + 1e-6; i++) value = track.Values[i];
        return value;
    }

    // ───────────── 가져오기 ─────────────

    /// <summary>그리지 못하지만 자리(계층)는 그대로 두는 노드 종류(알리지 않음).</summary>
    private static readonly HashSet<string> GodotPlainNodes = new(StringComparer.Ordinal)
    {
        "Node", "Node2D", "Sprite2D", "AnimatedSprite2D", "Marker2D", "Bone2D", "Skeleton2D", "CanvasGroup", "Area2D", "CollisionShape2D", "CollisionPolygon2D",
        "CharacterBody2D", "RigidBody2D", "StaticBody2D", "AnimatableBody2D", "Camera2D", "AudioStreamPlayer", "AudioStreamPlayer2D", "Timer", "RemoteTransform2D",
        "Path2D", "PathFollow2D", "RayCast2D", "ShapeCast2D", "VisibleOnScreenNotifier2D", "VisibleOnScreenEnabler2D", "AudioListener2D",
    };

    private static AnimScene ImportGodot(string path, Job job)
    {
        string root = GodotRoot(path);
        var file = ReadGodotFile(path, root, job);
        if (file.Nodes.Count == 0) throw new InvalidDataException(CoreStrings.FormatEngineImport_NoObjects(name: Path.GetFileName(path)));
        var resources = new GodotResources(root, job);

        // ── 노드 나무(parent = 맨 위 기준 경로) ──
        var byPath = new Dictionary<string, GodotNode>(StringComparer.Ordinal);
        GodotNode? top = null;
        var players = new List<GodotNode>();
        foreach (var section in file.Nodes)
        {
            string name = section.Attribute("name") ?? "", parent = section.Attribute("parent") ?? "";
            var node = new GodotNode(name, section.Attribute("type") ?? "", section) { Instance = section.Attributes.ContainsKey("instance") || section.Attributes.ContainsKey("instance_placeholder") };
            if (!section.Attributes.ContainsKey("parent"))
            {
                if (top is not null) continue;
                top = node;
                byPath["."] = node;
                continue;
            }
            if (!byPath.TryGetValue(parent, out var owner)) continue;
            node.Parent = owner;
            if ((node.Depth = owner.Depth + 1) > MaxDepth) throw new InvalidDataException(CoreStrings.EngineImport_TooManyObjects);
            owner.Children.Add(node);
            byPath.TryAdd(parent == "." ? name : parent + "/" + name, node);
            if (node.Type is "AnimationPlayer") players.Add(node);
        }
        if (top is null) throw new InvalidDataException(CoreStrings.FormatEngineImport_NoObjects(name: Path.GetFileName(path)));
        // 건너뛰는 것: 넣은 씬(VFX 등)과 그 아래, AnimationPlayer·AnimationTree
        bool Skipped(GodotNode n)
        {
            for (var p = n; p is not null; p = p.Parent)
                if (p.Instance || p.Type is "AnimationPlayer" or "AnimationTree") return true;
            return false;
        }
        foreach (var node in top.SelfAndDescendants())
        {
            if (node.Instance) job.Warn(CoreStrings.FormatEngineImport_Warning_NestedPrefab(name: node.Name));
            else if (node.Type is "GPUParticles2D" or "CPUParticles2D") job.Warn(CoreStrings.EngineImport_Warning_Particles);
            else if (node.Type is not ("AnimationPlayer" or "AnimationTree") && !GodotPlainNodes.Contains(node.Type) && !Skipped(node))
                job.Warn(CoreStrings.FormatEngineImport_Warning_NodeType(type: node.Type));
        }
        if (players.Count > 1) job.Warn(CoreStrings.FormatEngineImport_Warning_OtherAnimators(name: players[0].Name));

        // ── 애니메이션(AnimationPlayer의 라이브러리 — 자동 재생하는 것이 먼저, RESET은 뺌) ──
        var animations = new List<GodotAnimation>();
        GodotNode? pathBase = null;
        if (players.Count > 0)
        {
            var player = players[0];
            pathBase = GodotResolve(player, player["root_node"]?.AsString() ?? "..", top);
            foreach (var (libraryKey, library) in player["libraries"]?.Pairs ?? [])
            {
                if (GodotRef(library, "SubResource") is not { } id || !file.Internal.TryGetValue(id, out var librarySection))
                {
                    job.Warn(CoreStrings.EngineImport_Warning_ExternalAnimations);
                    continue;
                }
                foreach (var (key, value) in librarySection["_data"]?.Pairs ?? [])
                {
                    string name = (libraryKey.AsString() is { Length: > 0 } prefix ? prefix + "/" : "") + (key.AsString() ?? "");
                    if (GodotRef(value, "SubResource") is { } animationId && file.Internal.TryGetValue(animationId, out var animationSection))
                        animations.Add(ReadGodotAnimation(animationSection, name, job));
                    else job.Warn(CoreStrings.EngineImport_Warning_ExternalAnimations);
                }
            }
            if (animations.Count > 1) animations.RemoveAll(a => a.Name == "RESET");
            if (player["autoplay"]?.AsString() is { Length: > 0 } autoplay && animations.FindIndex(a => a.Name == autoplay) is > 0 and var first)
            {
                var start = animations[first];
                animations.RemoveAt(first);
                animations.Insert(0, start);
            }
            if (animations.Count > MaxActions) throw new InvalidDataException(CoreStrings.EngineImport_TooManyAnimations);
        }
        if (animations.Count == 0) job.Warn(CoreStrings.EngineImport_Warning_NoAnimations);

        var scene = new AnimScene { Fps = GodotFps(animations) };
        double fps = scene.Fps;
        // 씬 파일의 시각은 7자리 수(0.566667)라 프레임 시각(17 ÷ 30)과 끝자리가 다르다 — 프레임에 놓인 키는 그 프레임 시각으로 맞춘다(키 바로 앞 값을 읽지 않게)
        double Snap(double t) => t * fps is var f && Math.Abs(f - Math.Round(f)) <= 1e-3 ? Math.Round(f) / fps : t;
        foreach (var animation in animations)
        {
            animation.Length = Snap(animation.Length);
            animation.FromChickxel = file.External.ContainsKey(AnimEngineExport.GodotAtlasId);
            foreach (var (_, _, track) in animation.Tracks)
                for (int i = 0; i < track.Times.Length; i++) track.Times[i] = Snap(track.Times[i]);
        }
        var lengths = animations.Select(a => (int)Math.Round(a.Length * fps)).ToList();
        if (lengths.Any(l => l > MaxFrames)) throw new InvalidDataException(CoreStrings.EngineImport_TooLong);
        var lasts = animations.Select((a, i) => a.Loop ? Math.Max(0, lengths[i] - 1) : lengths[i]).ToList();

        // ── 트랙을 노드에 건다 ──
        var methods = new List<(int Action, GodotTrack Track)>();
        var audios = new List<(int Action, GodotTrack Track)>();
        for (int a = 0; a < animations.Count; a++)
            foreach (var (target, property, track) in animations[a].Tracks)
            {
                var node = pathBase is null ? null : GodotResolve(pathBase, target, top);
                if (node is not null && Skipped(node)) continue;
                if (track.Type == "method")
                {
                    // 넣은 씬 안쪽 노드를 부르는 메서드(VFX 켜고 끄기)는 그 씬과 함께 건너뜀
                    if (node is not null || !GodotUnderInstance(pathBase, target)) methods.Add((a, track));
                    continue;
                }
                // 오디오 트랙(소리 마커): 소리 노드가 어디 있든 소리 파일만 본다
                if (track.Type == "audio")
                {
                    if (node is not null || !GodotUnderInstance(pathBase, target)) audios.Add((a, track));
                    continue;
                }
                if (track.Type is not ("value" or "bezier"))
                {
                    job.Warn(CoreStrings.FormatEngineImport_Warning_Curve(name: track.Type));
                    continue;
                }
                if (node is null)
                {
                    // 넣은 씬 안쪽을 가리키는 트랙은 그 씬과 함께 건너뜀
                    if (!GodotUnderInstance(pathBase, target)) job.Warn(CoreStrings.FormatEngineImport_Warning_ObjectMissing(path: target));
                    continue;
                }
                if (!node.Tracks.TryGetValue(a, out var tracks)) node.Tracks[a] = tracks = new(StringComparer.Ordinal);
                tracks[property] = track;
            }

        // 맨 위 노드가 아무 일도 하지 않으면(내보낸 씬의 {이름} 노드) 빼고 그 자식을 맨 위에
        bool omitTop = top.Type is "Node2D" or "Node" && top.Tracks.Count == 0 && top.Children.Any(c => !Skipped(c))
                       && !new[] { "position", "rotation", "scale", "skew", "modulate", "visible", "z_index" }.Any(p => top[p] is not null);

        // ── 그림: 스프라이트 노드마다 모습(텍스처·자른 칸·offset)과 애니메이션마다 그림이 바뀌는 프레임 ──
        // 소리만 트는 노드(AudioStreamPlayer — 자리가 없는 노드, 내보낸 씬의 소리 마커용)는 오브젝트로 만들지 않는다
        var nodes = top.SelfAndDescendants().Where(n => !Skipped(n) && !(omitTop && n == top) && !(n.Type == "AudioStreamPlayer" && n.Children.Count == 0)).ToList();
        foreach (var node in nodes)
        {
            job.Check();
            if (node.Type == "AnimatedSprite2D") node.Frames = GodotSpriteFrames(file, node, resources, job);
            if (!node.IsSprite) continue;
            node.BaseLook = GodotLookAt(file, node, resources, job, -1, 0, animations, fps);
            for (int a = 0; a < animations.Count; a++)
            {
                if (node.Tracks.GetValueOrDefault(a) is not { } tracks) continue;
                string[] picture = ["texture", "offset", "offset:x", "offset:y", "frame", "frame_coords", "animation"];
                var used = picture.Where(tracks.ContainsKey).Select(p => tracks[p]).ToList();
                if (used.Count == 0) continue;
                // 끊어 바뀌는 트랙은 키 프레임에서만, 이어지는 offset은 프레임마다 볼 수 있음
                bool everyFrame = used.Any(t => t.Type == "bezier" || (t.Update != 1 && t.Interpolation != 0 && t.Times.Length > 1));
                var frames = everyFrame ? Enumerable.Range(0, lasts[a] + 1) : used.SelectMany(t => t.Times).Select(t => FrameFrom(t, fps)).Where(f => f <= lasts[a]);
                int action = a;
                node.Pictures[a] = StepKeys(frames, f => GodotLookAt(file, node, resources, job, action, f, animations, fps));
            }
        }

        // ── 오브젝트(노드 값 = 기본값) ──
        foreach (var node in nodes)
        {
            var parent = node.Parent is { Object: { } p } ? p : null;
            var o = new AnimObject { Name = node.Name, ParentId = parent?.Id };
            node.Object = o;
            scene.Objects.Add(o);
            SetBase(o, AnimProperty.PositionX, node["position"]?.Arg(0) ?? 0);
            SetBase(o, AnimProperty.PositionY, node["position"]?.Arg(1) ?? 0);
            SetBase(o, AnimProperty.RotationZ, node.Number("rotation") * RadToDeg);
            SetBase(o, AnimProperty.ScaleX, node["scale"]?.Arg(0, 1) ?? 1);
            SetBase(o, AnimProperty.ScaleY, node["scale"]?.Arg(1, 1) ?? 1);
            SetBase(o, AnimProperty.Opacity, Math.Clamp(node["modulate"]?.Arg(3, 1) ?? 1, 0, 1));
            SetBase(o, AnimProperty.PositionZ, GodotDepth(node, -1, 0, animations, fps));
            o.Visible = node.Flag("visible", true);
            if (node["modulate"] is { } tint && (tint.Arg(0, 1) < 0.999 || tint.Arg(1, 1) < 0.999 || tint.Arg(2, 1) < 0.999)) job.Warn(CoreStrings.EngineImport_Warning_Tint);
            foreach (var unsupported in (string[])["skew", "self_modulate", "show_behind_parent", "top_level", "y_sort_enabled"])
                if (node[unsupported] is not null) job.Warn(CoreStrings.FormatEngineImport_Warning_Curve(name: unsupported));
            if (!node.IsSprite) continue;
            SetPictures(o, node.Looks, FrameMs(scene.Fps), job);
            if (node.Frames is { } frames)
            {
                // AnimatedSprite2D: 애니메이션마다 태그, 프레임 길이는 SpriteFrames의 빠르기대로. 자동 재생이면 그 애니메이션을 틀고 아니면 지금 프레임에 멈춤
                double speed = Math.Abs(node.Number("speed_scale", 1));
                for (int i = 0; i < frames.Frames.Count && i < o.FrameDurations.Count; i++)
                    o.FrameDurations[i] = (int)Math.Clamp(Math.Round(frames.Frames[i].Ms / (speed > 1e-6 ? speed : 1)), 1, 3_600_000);
                foreach (var (name, from, count, _) in frames.Animations)
                    if (count > 0) o.Tags.Add(new AnimFrameTag(name, from, from + count - 1));
                string playing = node["autoplay"]?.AsString() ?? "";
                if (frames.Animations.FirstOrDefault(x => x.Name == playing && x.Count > 0) is { Name: not null } auto)
                    o.BaseClip = new AnimClip(AnimClipKind.Tag, auto.Name, Loop: auto.Loop ? AnimClipLoop.Loop : AnimClipLoop.Once);
                else if (o.Frames.Count > 1) o.BaseClip = new AnimClip(AnimClipKind.Frame, From: node.BaseLook);
            }
            else if (o.Frames.Count > 1) o.BaseClip = new AnimClip(AnimClipKind.Frame, From: node.BaseLook);
        }

        // ── 애니메이션마다 키 ──
        for (int a = 0; a < animations.Count; a++)
        {
            var animation = animations[a];
            if (a > 0) scene.SelectAction(scene.AddAction(animation.Name));
            scene.Action.Name = animation.Name;
            scene.Action.Loop = animation.Loop;
            int last = lasts[a];
            foreach (var node in nodes)
            {
                job.Check();
                var o = node.Object!;
                var tracks = node.Tracks.GetValueOrDefault(a);
                if (tracks is not null)
                {
                    // 값 하나짜리 속성 경로(position:x) 또는 벡터 속성(position)의 성분
                    EngineCurve? Curve(string property, string part, int component, double before, double scale = 1)
                    {
                        if (tracks.TryGetValue(property + ":" + part, out var single)) return GodotCurve(single, v => v.AsNumber(before), animation, before, scale);
                        return tracks.TryGetValue(property, out var whole) ? GodotCurve(whole, v => v.Arg(component, before), animation, before, scale) : null;
                    }
                    SetCurve(o, AnimProperty.PositionX, Curve("position", "x", 0, node["position"]?.Arg(0) ?? 0), fps, last);
                    SetCurve(o, AnimProperty.PositionY, Curve("position", "y", 1, node["position"]?.Arg(1) ?? 0), fps, last);
                    SetCurve(o, AnimProperty.ScaleX, Curve("scale", "x", 0, node["scale"]?.Arg(0, 1) ?? 1), fps, last);
                    SetCurve(o, AnimProperty.ScaleY, Curve("scale", "y", 1, node["scale"]?.Arg(1, 1) ?? 1), fps, last);
                    SetCurve(o, AnimProperty.Opacity, Curve("modulate", "a", 3, node["modulate"]?.Arg(3, 1) ?? 1), fps, last);
                    if (tracks.TryGetValue("rotation", out var rotation))
                    {
                        if (rotation.Interpolation == 4) job.Warn(CoreStrings.FormatEngineImport_Warning_Curve(name: "cubic_angle"));
                        SetCurve(o, AnimProperty.RotationZ, GodotCurve(rotation, v => v.AsNumber(), animation, node.Number("rotation"), RadToDeg), fps, last);
                    }
                    else if (tracks.TryGetValue("rotation_degrees", out var degrees))
                        SetCurve(o, AnimProperty.RotationZ, GodotCurve(degrees, v => v.AsNumber(), animation, node.Number("rotation") * RadToDeg), fps, last);
                    if (tracks.TryGetValue("visible", out var visible))
                    {
                        var shown = GodotValue.Null;
                        var keys = StepKeys(visible.Times.Select(t => FrameFrom(t, fps)).Where(f => f <= last),
                            f => (GodotStep(visible, f / fps, animation.Loop, null) ?? shown).AsBool(node.Flag("visible", true)) ? 1 : 0);
                        if (keys.Count > 1 || keys[0].Value != (o.Visible ? 1 : 0))
                        {
                            var track = new AnimTrack();
                            foreach (var (frame, value) in keys) track.Set(new AnimKey(frame, value, AnimEase.Step));
                            o.Tracks[AnimProperty.Active] = track;
                        }
                    }
                    if (tracks.TryGetValue("modulate", out var modulate) && modulate.Values.Any(v => v.Arg(0, 1) < 0.999 || v.Arg(1, 1) < 0.999 || v.Arg(2, 1) < 0.999))
                        job.Warn(CoreStrings.EngineImport_Warning_Tint);
                    foreach (var property in tracks.Keys)
                        if (!GodotKnownProperties.Contains(property)) job.Warn(CoreStrings.FormatEngineImport_Warning_Curve(name: property));
                }
                // 깊이: 자기나 조상의 z_index가 이 애니메이션에서 바뀌면 그 프레임마다
                var depthFrames = new List<int>();
                for (var p = node; p is not null; p = p.Parent)
                    if (p.Track(a, "z_index") is { } z) depthFrames.AddRange(z.Times.Select(t => FrameFrom(t, fps)).Where(f => f <= last));
                if (depthFrames.Count > 0)
                {
                    int action = a;
                    var depth = new AnimTrack();
                    foreach (int f in depthFrames.Append(0).Distinct().Order()) depth.Set(new AnimKey(f, (float)GodotDepth(node, action, f, animations, fps), AnimEase.Step));
                    SetTrack(o, AnimProperty.PositionZ, AnimEngineCurves.Trim(depth, o.BaseValue(AnimProperty.PositionZ)));
                }
                if (node.Pictures.GetValueOrDefault(a) is { } pictures && !(pictures.Count == 1 && pictures[0].Value == node.BaseLook))
                {
                    var swap = new AnimTrack();
                    foreach (var (frame, value) in pictures)
                    {
                        // 한 프레임을 붙잡아 두는 키: 그림 프레임의 길이(AnimatedSprite2D는 SpriteFrames의 빠르기대로라 장면 프레임보다 길 수 있음)가
                        // 애니메이션 길이를 늘리지 않게, 그 그림이 장면 프레임 하나 길이가 되는 빠르기로 둔다(보이는 그림은 같음)
                        double held = value < o.FrameDurations.Count ? o.FrameDurations[value] * fps / 1000 : 1;
                        swap.Set(new AnimKey(frame, 0, AnimEase.Linear, new AnimClip(AnimClipKind.Frame, From: value, Speed: held > 1 + 1e-6 ? (float)held : 1)));
                    }
                    o.Tracks[AnimProperty.Clip] = swap;
                }
            }
            HoldLength(scene, lengths[a], nodes.FirstOrDefault()?.Object);
        }
        for (int a = 0; a < animations.Count; a++)
        {
            int action = a;
            GodotMarkers(scene, a, methods.Where(m => m.Action == action).Select(m => m.Track), audios.Where(m => m.Action == action).Select(m => m.Track), file, fps, lasts[a], job);
        }
        scene.SelectAction(0);
        return scene;
    }

    /// <summary>값 트랙으로 옮기는 노드 속성(나머지는 알림).</summary>
    private static readonly HashSet<string> GodotKnownProperties = new(StringComparer.Ordinal)
    {
        "position", "position:x", "position:y", "rotation", "rotation_degrees", "scale", "scale:x", "scale:y", "visible", "modulate", "modulate:a", "z_index",
        "texture", "offset", "offset:x", "offset:y", "frame", "frame_coords", "animation",
    };

    /// <summary>초당 프레임: 모든 키 시각·길이가 프레임에 놓이는 값(애니메이션의 step이 먼저, 다음 흔한 값들 — 없으면 step, 그것도 없으면 30).</summary>
    private static int GodotFps(List<GodotAnimation> animations)
    {
        var times = animations.SelectMany(a => a.Tracks.SelectMany(t => t.Track.Times).Append(a.Length)).Distinct().Take(20000).ToList();
        var steps = animations.Where(a => a.Step > 1e-6).Select(a => (int)Math.Clamp(Math.Round(1 / a.Step), 1, 120)).Distinct().ToList();
        foreach (int fps in steps.Concat([30, 60, 24, 12, 10, 20, 15, 25, 50, 8, 6, 5, 120, 100]))
            if (times.All(t => Math.Abs(t * fps - Math.Round(t * fps)) <= 1e-3)) return fps;
        return steps.Count > 0 ? steps[0] : 30;
    }

    /// <summary>노드 경로(<c>.</c>·<c>..</c>·<c>자식/손자</c>·<c>%이름</c>)가 가리키는 노드(없으면 null).</summary>
    private static GodotNode? GodotResolve(GodotNode from, string path, GodotNode top)
    {
        var node = from;
        if (path.StartsWith('/')) return null;
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".") continue;
            node = part == ".." ? node.Parent
                : part.StartsWith('%') ? top.SelfAndDescendants().FirstOrDefault(n => n.Name == part[1..])
                : node.Children.FirstOrDefault(c => c.Name == part);
            if (node is null) return null;
        }
        return node;
    }

    /// <summary>경로가 넣은 씬(건너뛴 노드)의 안쪽을 가리키는지(그 씬 파일 안의 노드라 이 씬에는 없음).</summary>
    private static bool GodotUnderInstance(GodotNode? from, string path)
    {
        var node = from;
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (node is null) return false;
            if (node.Instance) return true;
            node = part == "." ? node : part == ".." ? node.Parent : node.Children.FirstOrDefault(c => c.Name == part);
        }
        return node?.Instance == true;
    }

    /// <summary>
    /// 노드의 깊이(위치 Z — 부모 기준): z_index가 부모 것에 더해지면(z_as_relative) 그 값 그대로, 아니면 부모의 깊이를 뺀 값.
    /// <paramref name="action"/>이 −1이면 노드 값, 아니면 그 애니메이션의 프레임 <paramref name="frame"/>에서.
    /// </summary>
    private static double GodotDepth(GodotNode node, int action, int frame, List<GodotAnimation> animations, double fps)
    {
        double Own(GodotNode n)
        {
            var before = n["z_index"];
            var value = action >= 0 && n.Track(action, "z_index") is { } track ? GodotStep(track, frame / fps, animations[action].Loop, before) : before;
            return value?.AsNumber() ?? 0;
        }
        double Total(GodotNode n) => Own(n) + (n.Parent is { } parent && n.Flag("z_as_relative", true) ? Total(parent) : 0);
        if (node.Flag("z_as_relative", true)) return Own(node);
        return Own(node) - (node.Parent is { } above ? Total(above) : 0);
    }

    /// <summary>AnimatedSprite2D의 SpriteFrames(씬 안 리소스 또는 <c>.tres</c>)를 읽는다. 없거나 읽을 수 없으면 null.</summary>
    private static GodotFrames? GodotSpriteFrames(GodotFile file, GodotNode node, GodotResources resources, Job job)
    {
        var value = node["sprite_frames"];
        GodotFile? owner = file;
        GodotSection? section = null;
        if (GodotRef(value, "SubResource") is { } sub) file.Internal.TryGetValue(sub, out section);
        else if (GodotRef(value, "ExtResource") is { } ext && file.External.TryGetValue(ext, out var resource) && resource.File is not null)
        {
            owner = resources.File(resource.File);
            section = owner?.Resource;
        }
        if (owner is null || section?["animations"] is not { Kind: GodotKind.Array } animations) return null;
        var frames = new GodotFrames();
        foreach (var animation in animations.Items)
        {
            double speed = animation["speed"]?.AsNumber(5) ?? 5;
            if (!(speed > 1e-6)) speed = 5;
            int from = frames.Frames.Count;
            foreach (var frame in animation["frames"]?.Items ?? [])
            {
                if (frames.Frames.Count >= MaxPictures) throw new InvalidDataException(CoreStrings.EngineImport_TooManyPictures);
                double duration = frame["duration"]?.AsNumber(1) ?? 1;
                frames.Frames.Add((owner, frame["texture"] ?? GodotValue.Null, (int)Math.Clamp(Math.Round(1000 * (duration > 0 ? duration : 1) / speed), 1, 3_600_000)));
            }
            frames.Animations.Add((animation["name"]?.AsString() ?? "", from, frames.Frames.Count - from, animation["loop"]?.AsBool(true) ?? true));
        }
        // 프레임 번호 = 모습 번호가 되게 모든 프레임을 차례대로 모습으로
        for (int i = 0; i < frames.Frames.Count; i++) GodotAddLook(node, "frame:" + i.ToString(CultureInfo.InvariantCulture), resources.Image(frames.Frames[i].File, frames.Frames[i].Texture), null, node, 0, 0, job, unique: true);
        return frames;
    }

    /// <summary>
    /// 스프라이트 노드가 그 때 보이는 모습의 번호(<see cref="GodotNode.Looks"/>): 텍스처(Sprite2D는 region·hframes/vframes의 칸까지)와 offset·centered·뒤집기에서
    /// 그림과 피벗을 정한다. <paramref name="action"/>이 −1이면 노드 값.
    /// </summary>
    private static int GodotLookAt(GodotFile file, GodotNode node, GodotResources resources, Job job, int action, int frame, List<GodotAnimation> animations, double fps)
    {
        double time = frame / fps;
        bool loop = action >= 0 && animations[action].Loop;
        GodotValue? Step(string property) => action >= 0 && node.Track(action, property) is { } track ? GodotStep(track, time, loop, node[property]) : node[property];
        double Offset(string part, int component)
        {
            double before = node["offset"]?.Arg(component) ?? 0;
            if (action < 0) return before;
            if (node.Track(action, "offset:" + part) is { } single) return GodotCurve(single, v => v.AsNumber(before), animations[action], before).Value(time);
            return node.Track(action, "offset") is { } whole ? GodotCurve(whole, v => v.Arg(component, before), animations[action], before).Value(time) : before;
        }
        double offsetX = Math.Round(Offset("x", 0), 3), offsetY = Math.Round(Offset("y", 1), 3);
        if (node.Frames is { } frames)
        {
            // AnimatedSprite2D: 고른 애니메이션의 프레임 번호 → 이어 붙인 번호
            string name = Step("animation")?.AsString() ?? "default";
            var animation = frames.Animations.FirstOrDefault(x => x.Name == name);
            if (animation.Count <= 0) return GodotAddLook(node, "", null, null, node, 0, 0, job);
            int index = animation.From + (int)Math.Clamp(Step("frame")?.AsNumber() ?? 0, 0, animation.Count - 1);
            // offset이 노드 값과 같으면 미리 넣어 둔 프레임 그대로, 다르면 그 자리의 모습을 따로
            if (offsetX == Math.Round(node["offset"]?.Arg(0) ?? 0, 3) && offsetY == Math.Round(node["offset"]?.Arg(1) ?? 0, 3)) return index;
            return GodotAddLook(node, string.Create(CultureInfo.InvariantCulture, $"frame:{index}|{offsetX:R}|{offsetY:R}"),
                resources.Image(frames.Frames[index].File, frames.Frames[index].Texture), null, node, offsetX, offsetY, job);
        }
        var texture = Step("texture");
        int columns = (int)Math.Clamp(node.Number("hframes", 1), 1, 4096), rows = (int)Math.Clamp(node.Number("vframes", 1), 1, 4096);
        int cell = Step("frame_coords") is { } coords && coords.Kind == GodotKind.Call ? (int)coords.Arg(1) * columns + (int)coords.Arg(0) : (int)(Step("frame")?.AsNumber() ?? 0);
        cell = Math.Clamp(cell, 0, columns * rows - 1);
        string key = string.Create(CultureInfo.InvariantCulture, $"{texture?.Source}|{cell}|{offsetX:R}|{offsetY:R}");
        if (node.LookIndex.TryGetValue(key, out int found)) return found;
        var image = resources.Image(file, texture);
        System.Drawing.Rectangle? cut = null;
        if (image is not null)
        {
            if (node.Flag("region_enabled") && node["region_rect"] is { } region && region.IsCall("Rect2")) image = resources.Cut(image, region.Arg(0), region.Arg(1), region.Arg(2), region.Arg(3));
            if (image is not null && (columns > 1 || rows > 1))
            {
                int w = image.Width / columns, h = image.Height / rows;
                cut = new System.Drawing.Rectangle(cell % columns * w, cell / columns * h, w, h);
            }
        }
        return GodotAddLook(node, key, image, cut, node, offsetX, offsetY, job);
    }

    /// <summary>
    /// 모습을 노드에 더하고 번호를 돌려준다(같은 <paramref name="key"/>면 있던 번호 — <paramref name="unique"/>면 늘 새로). 그림이 없으면 빈 모습.
    /// 피벗 = (centered면 그림 가운데) − offset, flip_h·flip_v는 그림을 그 자리에서 뒤집는다.
    /// </summary>
    private static int GodotAddLook(GodotNode node, string key, PixelImage? image, System.Drawing.Rectangle? cut, GodotNode settings, double offsetX, double offsetY, Job job,
        bool unique = false)
    {
        if (!unique && node.LookIndex.TryGetValue(key, out int known)) return known;
        if (image is not null && cut is { } cell)
        {
            if (cell.Width < 1 || cell.Height < 1) image = null;
            else
            {
                job.CountPicture(cell.Width, cell.Height);
                image = image.Crop(cell);
            }
        }
        Look? look = null;
        if (image is not null)
        {
            bool flipX = settings.Flag("flip_h"), flipY = settings.Flag("flip_v");
            if (flipX || flipY)
            {
                job.CountPicture(image.Width, image.Height);
                image = Flipped(image, flipX, flipY);
            }
            bool centered = settings.Flag("centered", true);
            if (unique) (offsetX, offsetY) = (settings["offset"]?.Arg(0) ?? 0, settings["offset"]?.Arg(1) ?? 0);
            look = new Look(key, image, (centered ? image.Width / 2.0 : 0) - offsetX, (centered ? image.Height / 2.0 : 0) - offsetY);
        }
        if (node.Looks.Count >= MaxPictures) throw new InvalidDataException(CoreStrings.EngineImport_TooManyPictures);
        node.Looks.Add(look);
        if (!unique) node.LookIndex[key] = node.Looks.Count - 1;
        return node.Looks.Count - 1;
    }
}
