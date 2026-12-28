using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

/// <summary>애니메이션 장면을 내보낼 게임 엔진.</summary>
public enum AnimEngine
{
    /// <summary>Unity: 아틀라스 PNG(+ 스프라이트 칸 <c>.meta</c>), 프리팹, 애니메이션 클립, Animator Controller.</summary>
    Unity,
    /// <summary>Godot 4: 아틀라스 PNG와 씬(<c>.tscn</c> — 노드, AnimationPlayer).</summary>
    Godot,
}

/// <summary>애니메이션 엔진 내보내기에서 VFX를 옮기는 방식(차례 = 내보내기 창의 목록 차례).</summary>
public enum AnimVfxMode
{
    /// <summary>
    /// 치킥셀 런타임(기본): 치킥셀의 파티클 시뮬레이션을 엔진 안에서 돌리는 스크립트·DLL을 넣어, 오브젝트의 실제 움직임으로 치킥셀과 같은 픽셀을 그린다
    /// (Unity — <see cref="AnimEngineExport.UnityRuntimeFolder"/>; Godot는 아직 없어 픽셀 프레임으로 — <see cref="AnimEngineExport.EffectiveVfxMode"/>).
    /// </summary>
    Runtime,
    /// <summary>픽셀 프레임: 치킥셀이 장면 프레임마다 그린 그림 그대로 스프라이트로 구워 넣음(이 애니메이션에 묶임 — 엔진에서 고칠 수 없음).</summary>
    Pixels,
    /// <summary>엔진 파티클: VFX를 엔진의 파티클 시스템으로 옮김(엔진에서 고칠 수 있고 매끄럽지만 모습이 다름).</summary>
    Particles,
}

/// <summary>
/// 애니메이션 장면 → 게임 엔진 네이티브 에셋. 그림은 한 장의 아틀라스(투명 가장자리 잘라 냄, 같은 그림은 하나), 움직임은 키를 늘리지 않은 곡선
/// (우리 키 모양을 엔진 곡선으로 정확히 옮김 — <see cref="AnimCurves"/>), 계층은 장면 계층 그대로. 같은 장면을 다시 내보내면 내용이 같은 파일은 다시 쓰지 않는다.
/// </summary>
public static partial class AnimEngineExport
{
    private const string PngExtension = ".png";

    /// <summary>
    /// <paramref name="folder"/>에 <c>{name}.*</c>로 쓴다. 쓴 파일 경로(Unity는 <c>.meta</c>까지)를 <see cref="OutputPaths"/> 차례로 돌려준다.
    /// 다른 VFX 방식(<paramref name="vfx"/>가 아닌 것)으로 써 두었던 VFX 파일은 지운다. 쓰지 못하면 <see cref="IOException"/>(권한 문제도 IOException으로 감쌈).
    /// </summary>
    /// <param name="sources">Unity: 원본 문서가 내보낸 스프라이트 — 그림이 같은 프레임은 그것을 가리키고(피벗이 다르면 SpriteRenderer를 자식으로 옮겨 맞춤), 나머지만 <c>{name}.png</c> 아틀라스에 모은다(모두 찾으면 아틀라스를 쓰지 않음).</param>
    /// <param name="vfx">VFX를 옮기는 방식(치킥셀 런타임 — <see cref="WriteRuntimeVfx"/>, 픽셀 프레임 — <see cref="WritePixelVfx"/>, 엔진 파티클 — <see cref="WriteUnityVfx"/>·<see cref="WriteGodotVfx"/>).</param>
    public static IReadOnlyList<string> Export(AnimScene scene, string folder, string name, AnimEngine engine, AnimSourceSprites? sources = null,
        AnimVfxMode vfx = AnimVfxMode.Runtime)
    {
        name = name.Normalize(); // 파일 이름은 NFC(FileNames.Stem)
        vfx = EffectiveVfxMode(engine, vfx);
        try
        {
            Directory.CreateDirectory(folder);
            var takes = Takes(scene, name);
            var events = PlanEvents(scene, name, engine);
            if (events is not null) CheckSounds(events);
            var written = OutputPaths(scene, folder, name, engine, vfx);
            if (engine == AnimEngine.Unity)
            {
                var parts = vfx switch
                {
                    AnimVfxMode.Runtime => WriteRuntimeVfx(scene, folder, name),
                    AnimVfxMode.Pixels => WritePixelVfx(scene, takes, folder, name, engine),
                    _ => WriteUnityVfx(scene, folder, name),
                };
                if (!ExportUnity(takes, folder, name, sources, parts, events))
                    written = [.. written.Where(p => !p.StartsWith(Path.Combine(folder, name + PngExtension), StringComparison.OrdinalIgnoreCase))];
            }
            else ExportGodot(takes, folder, name, vfx == AnimVfxMode.Pixels ? WritePixelVfx(scene, takes, folder, name, engine) : WriteGodotVfx(scene, folder, name), events);
            DeleteOtherVfxMode(scene, folder, name, engine, vfx, written);
            return written;
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new IOException(ex.Message, ex);
        }
    }

    /// <summary>
    /// <see cref="Export"/>가 쓸 파일 경로(덮어쓰기 확인용). Unity 클립은 애니메이션이 하나면 <c>{name}.anim</c>, 여럿이면 애니메이션마다
    /// <c>{name}_{애니메이션 이름}.anim</c>(<see cref="ClipFileNames"/>). VFX가 있으면 <c>{name}_VFX</c> 폴더의 VFX 파일까지(<paramref name="vfx"/> 방식대로).
    /// </summary>
    public static IReadOnlyList<string> OutputPaths(AnimScene scene, string folder, string name, AnimEngine engine, AnimVfxMode vfx = AnimVfxMode.Runtime)
    {
        name = name.Normalize();
        vfx = EffectiveVfxMode(engine, vfx);
        string P(string file) => Path.Combine(folder, file);
        if (engine == AnimEngine.Godot)
            return [P(name + PngExtension), P(name + ProjectExport.GodotSceneExtension), .. VfxOutputPaths(scene, folder, name, engine, vfx), .. EventOutputPaths(scene, folder, name, engine)];
        var files = new List<string> { name + PngExtension, name + ProjectExport.PrefabExtension };
        files.AddRange(ClipFileNames(scene, name).Select(c => c + ProjectExport.ClipExtension));
        files.Add(name + ProjectExport.ControllerExtension);
        return [.. files.SelectMany(f => new[] { P(f), UnityMeta.GetMetaPath(P(f)) }), .. VfxOutputPaths(scene, folder, name, engine, vfx), .. EventOutputPaths(scene, folder, name, engine)];
    }

    /// <summary>엔진이 실제로 쓰는 VFX 방식: 치킥셀 런타임은 Unity에만 있어 Godot는 픽셀 프레임으로.</summary>
    public static AnimVfxMode EffectiveVfxMode(AnimEngine engine, AnimVfxMode vfx)
        => engine == AnimEngine.Godot && vfx == AnimVfxMode.Runtime ? AnimVfxMode.Pixels : vfx;

    /// <summary>애니메이션마다 엔진에서 쓸 이름(비면 "Animation", 겹치면 숫자 — 목록 차례).</summary>
    private static List<string> ActionNames(AnimScene scene)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        return [.. scene.Actions.Select(a => ProjectExport.Unique(used, string.IsNullOrWhiteSpace(a.Name) ? "Animation" : a.Name.Trim()))];
    }

    /// <summary>Unity 클립 파일 이름(확장자 없이): 애니메이션이 하나면 <paramref name="name"/>, 여럿이면 <c>{name}_{애니메이션}</c>.</summary>
    private static List<string> ClipFileNames(AnimScene scene, string name)
    {
        if (scene.Actions.Count <= 1) return [name];
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { name };
        return [.. ActionNames(scene).Select(a => ProjectExport.Unique(used, name + "_" + ProjectExport.CleanFileName(a)))];
    }

    /// <summary>
    /// 내보낼 애니메이션 하나: 그 애니메이션을 고른 장면(돌리는 3D 오브젝트는 그림으로 굳힘 — 엔진이 다시 그릴 수 없음), 그 계층, 엔진 이름, 클립 파일 이름, 되풀이.
    /// </summary>
    private sealed record Take(AnimScene Scene, string Name, string ClipFile, bool Loop)
    {
        public List<Item> Items { get; set; } = [];
    }

    /// <summary>애니메이션마다 <see cref="Take"/>(목록 차례 — 첫 애니메이션이 엔진의 기본 애니메이션).</summary>
    private static List<Take> Takes(AnimScene scene, string name)
    {
        var names = ActionNames(scene);
        var files = ClipFileNames(scene, name);
        return [.. scene.Actions.Select((a, i) => new Take(AnimModelBake.Baked(scene.WithAction(i)), scene.Actions.Count <= 1 ? name : names[i], files[i], a.Loop))];
    }

    // ───────────── 공통 ─────────────

    /// <summary>계층의 오브젝트 하나: 엔진 이름(형제끼리 겹치지 않게), 맨 위 기준 경로(<c>부모/자식</c>), 계층 차례 번호(그리는 차례), 부모·자식.</summary>
    private sealed class Item(AnimObject o, int order)
    {
        public AnimObject Object { get; } = o;
        public int Order { get; } = order;
        public Item? Parent { get; set; }
        public List<Item> Children { get; } = [];
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";

        /// <summary>자기부터 맨 위 조상까지.</summary>
        public IEnumerable<Item> SelfAndAncestors()
        {
            for (var i = this; i is not null; i = i.Parent) yield return i;
        }
    }

    /// <summary>
    /// 장면 계층(<see cref="AnimScene.Tree"/>의 깊이대로 — 고리·없는 부모도 계층 창과 같게)을 짜고 이름을 붙인다.
    /// <paramref name="reservedRoot"/>는 맨 위 단계에서 오브젝트가 쓰지 못할 이름(엔진이 따로 쓰는 노드).
    /// </summary>
    private static List<Item> BuildTree(AnimScene scene, Func<string, string> clean, params string[] reservedRoot)
    {
        var items = new List<Item>();
        var stack = new List<Item>();
        foreach (var (o, depth) in scene.Tree())
        {
            var item = new Item(o, items.Count);
            int d = Math.Min(depth, stack.Count);
            stack.RemoveRange(d, stack.Count - d);
            item.Parent = stack.Count > 0 ? stack[^1] : null;
            item.Parent?.Children.Add(item);
            stack.Add(item);
            items.Add(item);
        }
        void Name(IEnumerable<Item> siblings, string parentPath, IEnumerable<string> reserved)
        {
            var used = new HashSet<string>(reserved, StringComparer.Ordinal);
            foreach (var s in siblings)
            {
                s.Name = ProjectExport.Unique(used, clean(s.Object.Name));
                s.Path = parentPath.Length == 0 ? s.Name : parentPath + "/" + s.Name;
                Name(s.Children, s.Path, []);
            }
        }
        Name(items.Where(i => i.Parent is null), "", reservedRoot);
        return items;
    }

    /// <summary>
    /// 값이 바뀌는 트랙(키가 없거나 모두 같은 값이면 null — 고정 값). 엔진이 따라 할 수 없는 모양(<paramref name="exact"/>가 아님)의 구간과,
    /// <paramref name="shapes"/>가 아니면 직접 다듬은 모양의 구간도 프레임마다 키로 푼다.
    /// </summary>
    private static AnimTrack? Moving(AnimObject o, AnimProperty p, Func<AnimEase, bool> exact, bool shapes)
        => o.TrackOf(p) is { } t && !AnimCurves.IsConstant(t) ? t.Baked(exact, shapes) : null;

    /// <summary>장면 프레임에 보이는 그림 프레임 번호(그림 애니메이션 키대로 — 같은 그림이 여러 번 있으면 처음 것, 내용이 같아 결과도 같음).</summary>
    private static int FrameIndexAt(AnimScene scene, AnimObject o, int frame)
        => o.Frames.Count <= 1 ? 0 : Math.Max(0, o.Frames.IndexOf(o.FrameAt(frame, scene.Fps)));

    /// <summary>켜짐이 바뀌는 키(바뀌는 곳만 — 처음 키는 늘 넣음). 키가 없거나 한 번도 바뀌지 않으면 null(고정 값 — 노드에 씀).</summary>
    private static List<(int Frame, bool On)>? ActiveKeys(AnimObject o)
    {
        if (o.TrackOf(AnimProperty.Active) is not { } track) return null;
        var keys = new List<(int Frame, bool On)>();
        foreach (var k in track.Keys)
        {
            bool on = k.Value >= 0.5f;
            if (keys.Count == 0 || keys[^1].On != on) keys.Add((k.Frame, on));
        }
        return keys.Count > 1 ? keys : null;
    }

    private static double Fps(AnimScene scene) => Math.Max(1, scene.Fps);

    private static int Length(AnimScene scene) => Math.Max(1, scene.Length);

    /// <summary>
    /// 그 오브젝트의 불투명도가 0~1 밖으로 나가지 않고 키 모양 그대로 움직이는지(엔진이 정확히 따라 할 수 있음 — 키가 0~1 안이고 지나치는 모양이 없음).
    /// 아니면 프레임마다 자른 값을 쓴다.
    /// </summary>
    private static bool OpacityInRange(AnimTrack track)
        => track.Keys.All(k => k.Value is >= 0 and <= 1) && track.Keys.SkipLast(1).All(k => !AnimTrack.Overshoots(k));

    private static double Opacity(AnimObject o, double frame) => Math.Clamp(o.Evaluate(AnimProperty.Opacity, frame), 0, 1);

    /// <summary>PNG를 내용이 다를 때만 쓴다(엔진이 다시 가져오지 않게).</summary>
    private static void WritePngIfChanged(PixelImage image, string path)
    {
        using var stream = new MemoryStream();
        PngIO.Save(image, stream);
        WriteBytesIfChanged(stream.ToArray(), path);
    }

    /// <summary>파일을 내용이 다를 때만 쓴다(엔진이 다시 가져오지 않게).</summary>
    private static void WriteBytesIfChanged(byte[] bytes, string path)
    {
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return;
        AtomicFile.Write(path, bytes);
    }
}
