using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Slicing;
using SpriteRef = Chickxel.Core.IO.SpriteLibraryAssetWriter.SpriteRef;

namespace Chickxel.Core.Animation;

// VFX → 픽셀 프레임(AnimVfxMode.Pixels): VFX마다 치킥셀이 장면 프레임마다 그리는 그림(AnimRenderer.VfxPixels — 장면 픽셀 칸, 그림으로 만들 때처럼 칸에 맞춤,
// 불투명도까지)을 투명 가장자리를 잘라 VFX마다 아틀라스 한 장({name}_VFX/{VFX 파일 이름}_frames.png — 같은 그림은 하나)에 모으고, 맨 위 오브젝트 바로 아래
// 스프라이트 노드 하나(Unity SpriteRenderer, Godot Sprite2D — 왼쪽 위 피벗)의 그림·자리(잘라 낸 칸의 왼쪽 위 = 장면 좌표)·켜짐을 애니메이션마다 장면 프레임마다
// 끊어 바꾼다(스프라이트 그림이 바뀌는 걸음과 같음). 장면 좌표 그대로라 세계 공간 리본도 제자리에 남고, 엔진이 파티클을 돌리지 않으므로 Unity Animation 창·
// Godot 편집기에서 시간을 옮겨 봐도 치킥셀과 같은 그림이 보인다. 그리는 차례는 치킥셀처럼 효과는 주인 그림 바로 뒤·앞, VFX 오브젝트는 자기 자리
// (Unity 정렬 순서 — 주인의 칸, Godot z_index — 프레임마다 치킥셀이 그리는 차례).
public static partial class AnimEngineExport
{
    /// <summary>픽셀 프레임 아틀라스 파일 이름 꼬리(<c>{VFX 파일 이름}_frames.png</c>).</summary>
    private const string PixelSheetSuffix = "_frames";

    /// <summary>픽셀 프레임 노드 이름 꼬리(<c>{VFX 이름}_VFX</c>).</summary>
    private const string PixelNodeSuffix = "_VFX";

    /// <summary>장면 프레임 하나에 보이는 그림: 아틀라스 스프라이트 번호와 잘라 낸 칸의 왼쪽 위(장면 픽셀).</summary>
    private readonly record struct PixelLook(int Sprite, int X, int Y);

    /// <summary>VFX 하나를 구운 것: 아틀라스 PNG 경로, 스프라이트 칸, Unity 스프라이트(칸 차례), 애니메이션마다 장면 프레임마다 보이는 그림(없으면 null).</summary>
    private sealed class VfxPixels(string png, List<Rectangle> rects, List<PixelLook?[]> frames)
    {
        public string Png { get; } = png;
        public List<Rectangle> Rects { get; } = rects;
        public List<SpriteRef?> Refs { get; } = [];
        public List<PixelLook?[]> Frames { get; } = frames;

        /// <summary>
        /// 애니메이션 <paramref name="action"/>의 프레임마다 그림과 켜짐: 보이지 않는 프레임은 앞 그림(처음 보이기 전은 처음 그림, 이 애니메이션에 없으면
        /// 모든 애니메이션에서 처음 나온 그림 — 꺼져 있어 보이지 않음, 끊어 바꾸는 키를 줄임).
        /// </summary>
        public (PixelLook? Look, bool On)[] Steps(int action)
        {
            var frames = Frames[action];
            var held = frames.FirstOrDefault(l => l is not null) ?? Frames.SelectMany(f => f).FirstOrDefault(l => l is not null);
            var steps = new (PixelLook?, bool)[frames.Length];
            for (int f = 0; f < frames.Length; f++)
            {
                if (frames[f] is { } look) held = look;
                steps[f] = (held, frames[f] is not null);
            }
            return steps;
        }
    }

    /// <summary>장면에 엔진으로 옮길 VFX(켜진 VFX 효과·VFX 오브젝트)가 있는지.</summary>
    public static bool HasVfx(AnimScene scene) => VfxParts(scene).Count > 0;

    private static string PixelSheetPath(string vfxFolder, VfxPart p) => Path.Combine(vfxFolder, p.File + PixelSheetSuffix + PngExtension);

    /// <summary>
    /// VFX마다 애니메이션마다 장면 프레임마다 치킥셀이 그리는 그림을 굽고 아틀라스 PNG를 쓴다(내용이 같으면 다시 쓰지 않음, Unity는 스프라이트 칸 <c>.meta</c>도 —
    /// 칸 이름 <c>{VFX 파일 이름}_{번호}</c>, 왼쪽 위 피벗, 장면과 같은 픽셀 단위).
    /// </summary>
    private static List<VfxPart> WritePixelVfx(AnimScene scene, List<Take> takes, string folder, string name, AnimEngine engine)
    {
        var parts = VfxParts(scene);
        if (parts.Count == 0) return parts;
        var sub = VfxFolder(folder, name);
        Directory.CreateDirectory(sub);
        var first = takes[0].Scene;
        double ppu = first.PixelsPerUnit > 0 ? first.PixelsPerUnit : SpriteSettings.DefaultPixelsPerUnit;
        foreach (var p in parts)
        {
            var images = new List<PixelImage>();
            var byHash = new Dictionary<int, List<int>>();
            int Intern(PixelImage image)
            {
                var hash = new HashCode();
                hash.Add(image.Width);
                hash.Add(image.Height);
                hash.AddBytes(MemoryMarshal.AsBytes(image.Pixels.AsSpan()));
                int key = hash.ToHashCode();
                if (!byHash.TryGetValue(key, out var candidates)) byHash[key] = candidates = [];
                foreach (int i in candidates)
                    if (images[i].ContentEquals(image)) return i;
                candidates.Add(images.Count);
                images.Add(image);
                return images.Count - 1;
            }
            var frames = new List<PixelLook?[]>();
            for (int a = 0; a < takes.Count; a++)
            {
                var s = takes[a].Scene;
                var looks = new PixelLook?[Length(s)];
                // 효과는 그 애니메이션에만, VFX 오브젝트는 모든 애니메이션에
                var effect = p.Effect is not null && p.Action == a ? p.Effect : null;
                var vfxObject = p.Effect is null ? s.Find(p.OwnerId) : null;
                if (effect is not null || vfxObject is not null)
                    for (int f = 0; f < looks.Length; f++)
                        if (AnimRenderer.VfxPixels(s, f, effect, vfxObject) is { } px)
                            looks[f] = new PixelLook(Intern(px.Image), px.X, px.Y);
                frames.Add(looks);
            }

            PixelImage atlas;
            List<Rectangle> rects;
            if (images.Count == 0)
            {
                atlas = new PixelImage(1, 1);
                rects = [];
            }
            else
            {
                var pack = AtlasPacker.Pack(images.Select(i => i.Size).ToList(), new AtlasPackOptions(Spacing: 2, Order: AtlasPackOrder.LargestFirst));
                atlas = new PixelImage(pack.Size.Width, pack.Size.Height);
                for (int i = 0; i < images.Count; i++) atlas.Blit(images[i], images[i].Bounds, pack.Rects[i].X, pack.Rects[i].Y);
                rects = [.. pack.Rects.Take(images.Count)];
            }
            var png = PixelSheetPath(sub, p);
            WritePngIfChanged(atlas, png);
            var pixels = new VfxPixels(png, rects, frames);
            if (engine == AnimEngine.Unity)
            {
                var doc = new Document(atlas);
                doc.Sprite.Mode = SpriteMode.Multiple;
                doc.Sprite.PixelsPerUnit = (float)ppu;
                doc.Sprite.FilterMode = TextureFilter.Point;
                for (int i = 0; i < rects.Count; i++) doc.Slices.Add(new Slice(PixelSpriteName(p, i), rects[i], new Pivot(0, 1)));
                var metaPath = UnityMeta.GetMetaPath(png);
                UnityAssetWriter.WriteIfChanged(metaPath, UnityMeta.Generate(doc, UnityMeta.TryRead(metaPath)));
                var refs = ProjectExport.SpriteRefs(png);
                for (int i = 0; i < rects.Count; i++) pixels.Refs.Add(refs.GetValueOrDefault(PixelSpriteName(p, i)));
            }
            p.Pixels = pixels;
        }
        return parts;
    }

    private static string PixelSpriteName(VfxPart p, int sprite) => p.File + "_" + sprite.ToString(CultureInfo.InvariantCulture);

    /// <summary>픽셀 프레임 노드 이름(맨 위 오브젝트의 자식 이름과 겹치지 않게 부르는 쪽이 정함).</summary>
    private static string PixelNodeName(VfxPart p, Func<string, string> clean) => clean(p.Label + PixelNodeSuffix);

    /// <summary>
    /// 주인 하나에 붙은 픽셀 VFX들 사이의 칸(0 ~ 2 × <paramref name="reserve"/>, 주인 그림 = <paramref name="reserve"/>): 치킥셀처럼 뒤 효과는 목록 차례대로
    /// 그림 뒤(나중 것이 그림에 가깝게), 앞 효과·VFX 오브젝트는 그림 앞(나중 것이 그림에 가깝게).
    /// </summary>
    private static int PixelSlot(IReadOnlyList<VfxPart> parts, VfxPart p, int reserve)
    {
        var mine = parts.Where(x => x.OwnerId == p.OwnerId).ToList();
        if (p.Effect is { Front: false }) return mine.Where(x => x.Effect is { Front: false }).ToList().IndexOf(p);
        var front = mine.Where(x => x.Effect is not { Front: false }).ToList();
        return reserve + front.Count - front.IndexOf(p);
    }

    /// <summary>주인 하나에 붙은 픽셀 VFX의 가장 많은 한쪽 수(<see cref="PixelSlot"/>의 칸 수).</summary>
    private static int PixelReserve(IReadOnlyList<VfxPart> parts)
        => parts.Count == 0 ? 0 : parts.GroupBy(p => p.OwnerId).Max(g => Math.Max(g.Count(p => p.Effect is { Front: false }), g.Count(p => p.Effect is not { Front: false })));

    // ───────────── Unity ─────────────

    /// <summary>프리팹의 픽셀 프레임 오브젝트(첫 애니메이션 0프레임 모습 — 그 프레임에 보이지 않으면 꺼 둠): 맨 위 기준 자리(유닛), 정렬 순서 <paramref name="order"/>.</summary>
    private static UnityAssetWriter.Node UnityPixelNode(VfxPart p, double ppu, int order)
    {
        var px = p.Pixels!;
        var (look, on) = px.Steps(0) is { Length: > 0 } steps ? steps[0] : (null, false);
        return new UnityAssetWriter.Node(p.NodeName, on, (float)((look?.X ?? 0) / ppu), (float)(-(look?.Y ?? 0) / ppu), true,
            look is { } l ? px.Refs[l.Sprite] : null, order, []);
    }

    /// <summary>
    /// 애니메이션 하나의 클립에 픽셀 프레임 곡선을 더한다: 켜짐(m_IsActive — 늘), 이 애니메이션에 보이면 스프라이트와 자리(바뀌는 프레임마다 끊어 바꿈,
    /// 스프라이트는 끝 − 한 프레임에 마지막 키).
    /// </summary>
    private static void UnityPixelCurves(Take take, int action, IReadOnlyList<VfxPart> parts, double ppu,
        List<UnityAssetWriter.SpriteCurve> sprites, List<UnityAssetWriter.PositionCurve> positions, List<UnityAssetWriter.FloatCurve> floats)
    {
        double fps = Fps(take.Scene);
        foreach (var p in parts)
        {
            if (p.Pixels is not { } px) continue;
            var steps = px.Steps(action);
            var active = new List<UnityAssetWriter.CurveKey>();
            var images = new List<(float Time, SpriteRef? Sprite)>();
            var moves = new List<(float Time, float X, float Y)>();
            for (int f = 0; f < steps.Length; f++)
            {
                float t = (float)(f / fps);
                var (look, on) = steps[f];
                if (f == 0 || (active[^1].Value >= 0.5f) != on) active.Add(new(t, on ? 1 : 0, float.PositiveInfinity, float.PositiveInfinity));
                if (look is not { } l) continue;
                var sprite = px.Refs[l.Sprite];
                if (images.Count == 0 || !Equals(images[^1].Sprite, sprite)) images.Add((t, sprite));
                float x = (float)(l.X / ppu), y = (float)(-l.Y / ppu);
                if (moves.Count == 0 || moves[^1].X != x || moves[^1].Y != y) moves.Add((t, x, y));
            }
            floats.Add(new UnityAssetWriter.FloatCurve(p.NodeName, "m_IsActive", 1, active));
            if (!px.Frames[action].Any(l => l is not null)) continue;
            float last = (float)((steps.Length - 1) / fps);
            if (images[^1].Time < last - 1e-6f) images.Add((last, images[^1].Sprite));
            sprites.Add(new UnityAssetWriter.SpriteCurve(p.NodeName, images));
            positions.Add(new UnityAssetWriter.PositionCurve(p.NodeName, moves));
        }
    }

    // ───────────── Godot ─────────────

    private static string PixelAtlasId(int part, int sprite)
        => "AtlasTexture_vfx" + part.ToString(CultureInfo.InvariantCulture) + "_" + sprite.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// 애니메이션 하나에서 장면 프레임마다 치킥셀이 그리는 차례(노드 경로 → 프레임마다 순위, 0 = 맨 뒤): 오브젝트는 깊이 다음 계층 차례(<see cref="AnimRenderer.Layout"/>),
    /// VFX 오브젝트의 픽셀 노드는 그 오브젝트 바로 뒤 차례, 효과는 주인 바로 뒤(또는 앞 — 나중 효과가 주인에 가깝게).
    /// </summary>
    private static Dictionary<string, int[]> PixelDrawRanks(Take take, IReadOnlyList<VfxPart> parts)
    {
        var scene = take.Scene;
        int length = Length(scene);
        var ranks = new Dictionary<string, int[]>(StringComparer.Ordinal);
        foreach (var i in take.Items) ranks[i.Path] = new int[length];
        foreach (var p in parts) ranks[p.NodeName] = new int[length];
        var owners = parts.ToDictionary(p => p, p => take.Items.First(i => i.Object.Id == p.OwnerId));
        for (int f = 0; f < length; f++)
        {
            var entries = take.Items.Select(i => (Path: i.Path, Depth: DrawDepth(scene, i.Object, f), Order: i.Order * 2)).ToList();
            foreach (var p in parts)
                if (p.Effect is null) entries.Add((p.NodeName, DrawDepth(scene, owners[p].Object, f), owners[p].Order * 2 + 1));
            var order = entries.OrderBy(e => e.Depth).ThenBy(e => e.Order).Select(e => e.Path).ToList();
            foreach (var p in parts)
            {
                if (p.Effect is not { } e) continue;
                int at = order.IndexOf(owners[p].Path);
                order.Insert(e.Front ? at + 1 : at, p.NodeName);
            }
            for (int r = 0; r < order.Count; r++) ranks[order[r]][f] = r;
        }
        return ranks;
    }

    /// <summary>애니메이션 하나의 픽셀 프레임 노드 값들: 켜짐(visible), 그림(texture), 자리(position), 그리는 차례(z_index) — 모두 끊어 바꿈.</summary>
    private static IEnumerable<GodotChannel> GodotPixelChannels(Take take, int action, IReadOnlyList<VfxPart> parts, IReadOnlyDictionary<string, int[]> ranks)
    {
        double fps = Fps(take.Scene);
        int length = Length(take.Scene);
        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            var steps = p.Pixels!.Steps(action);
            int part = i;
            yield return new(p.NodeName + ":visible", 1, GodotSteps(length, fps, f => steps[f].On ? "true" : "false"));
            yield return new(p.NodeName + ":texture", 1, GodotSteps(length, fps, f => steps[f].Look is { } l ? $"SubResource(\"{PixelAtlasId(part, l.Sprite)}\")" : "null"));
            yield return new(p.NodeName + ":position", 1, GodotSteps(length, fps, f => steps[f].Look is { } l ? $"Vector2({Num(l.X)}, {Num(l.Y)})" : "Vector2(0.0, 0.0)"));
            var z = ranks[p.NodeName];
            yield return new(p.NodeName + ":z_index", 1, GodotSteps(length, fps, f => z[f].ToString(CultureInfo.InvariantCulture)));
        }
    }
}
