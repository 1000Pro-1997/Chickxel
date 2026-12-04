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

/// <summary>
/// 애니메이션 장면 → 게임 엔진 네이티브 에셋. 그림은 한 장의 아틀라스(투명 가장자리 잘라 냄, 같은 그림은 하나), 움직임은 키를 늘리지 않은 곡선
/// (우리 키 모양을 엔진 곡선으로 정확히 옮김 — <see cref="AnimCurves"/>), 계층은 장면 계층 그대로. 같은 장면을 다시 내보내면 내용이 같은 파일은 다시 쓰지 않는다.
/// </summary>
public static partial class AnimEngineExport
{
    private const string PngExtension = ".png";

    /// <summary>
    /// <paramref name="folder"/>에 <c>{name}.*</c>로 쓴다. 쓴 파일 경로(Unity는 <c>.meta</c>까지)를 <see cref="OutputPaths"/> 차례로 돌려준다.
    /// 쓰지 못하면 <see cref="IOException"/>(권한 문제도 IOException으로 감쌈).
    /// </summary>
    public static IReadOnlyList<string> Export(AnimScene scene, string folder, string name, AnimEngine engine)
    {
        try
        {
            Directory.CreateDirectory(folder);
            // 돌리는 3D 오브젝트는 엔진이 다시 그릴 수 없으니 장면 프레임마다 그린 그림으로 굳힌다
            scene = AnimModelBake.Baked(scene);
            if (engine == AnimEngine.Unity) ExportUnity(scene, folder, name);
            else ExportGodot(scene, folder, name);
            return OutputPaths(folder, name, engine);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new IOException(ex.Message, ex);
        }
    }

    /// <summary><see cref="Export"/>가 쓸 파일 경로(덮어쓰기 확인용 — 장면과 관계없이 늘 같음).</summary>
    public static IReadOnlyList<string> OutputPaths(string folder, string name, AnimEngine engine)
    {
        string P(string extension) => Path.Combine(folder, name + extension);
        if (engine == AnimEngine.Godot) return [P(PngExtension), P(ProjectExport.GodotSceneExtension)];
        var assets = new[] { PngExtension, ProjectExport.PrefabExtension, ProjectExport.ClipExtension, ProjectExport.ControllerExtension };
        return assets.SelectMany(e => new[] { P(e), UnityMeta.GetMetaPath(P(e)) }).ToList();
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
    /// 값이 바뀌는 트랙(키가 없거나 모두 같은 값이면 null — 고정 값). 엔진이 따라 할 수 없는 모양(<paramref name="exact"/>가 아님)의 구간은 프레임마다 키로 푼다.
    /// </summary>
    private static AnimTrack? Moving(AnimObject o, AnimProperty p, Func<AnimEase, bool> exact)
        => o.TrackOf(p) is { } t && !AnimCurves.IsConstant(t) ? t.Baked(exact) : null;

    /// <summary>장면 프레임에 보이는 그림 프레임 번호(그림 애니메이션 키대로 — 같은 그림이 여러 번 있으면 처음 것, 내용이 같아 결과도 같음).</summary>
    private static int FrameIndexAt(AnimScene scene, AnimObject o, int frame)
        => o.Frames.Count <= 1 ? 0 : Math.Max(0, o.Frames.IndexOf(o.FrameAt(frame, scene.Fps)));

    private static double Fps(AnimScene scene) => Math.Max(1, scene.Fps);

    private static int Length(AnimScene scene) => Math.Max(1, scene.Length);

    /// <summary>
    /// 그 오브젝트의 불투명도가 0~1 밖으로 나가지 않고 키 모양 그대로 움직이는지(엔진이 정확히 따라 할 수 있음 — 키가 0~1 안이고 지나치는 모양이 없음).
    /// 아니면 프레임마다 자른 값을 쓴다.
    /// </summary>
    private static bool OpacityInRange(AnimTrack track)
        => track.Keys.All(k => k.Value is >= 0 and <= 1) && track.Keys.SkipLast(1).All(k => !AnimTrack.Overshoots(k.Ease));

    private static double Opacity(AnimObject o, double frame) => Math.Clamp(o.Evaluate(AnimProperty.Opacity, frame), 0, 1);

    /// <summary>PNG를 내용이 다를 때만 쓴다(엔진이 다시 가져오지 않게).</summary>
    private static void WritePngIfChanged(PixelImage image, string path)
    {
        using var stream = new MemoryStream();
        PngIO.Save(image, stream);
        var bytes = stream.ToArray();
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return;
        AtomicFile.Write(path, bytes);
    }
}
