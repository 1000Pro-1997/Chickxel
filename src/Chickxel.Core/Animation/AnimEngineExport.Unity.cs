using System.Numerics;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using SpriteRef = Chickxel.Core.IO.SpriteLibraryAssetWriter.SpriteRef;

namespace Chickxel.Core.Animation;

// Unity: 아틀라스(Multiple 모드 스프라이트 칸 — 피벗이 칸에 들어감), 프리팹(맨 위 {name} 오브젝트에 Animator, 그 아래 장면 계층), 애니메이션마다 클립, Controller(애니메이션마다 상태).
public static partial class AnimEngineExport
{
    /// <summary>
    /// 오일러 곡선의 회전 차례. 우리 회전은 X → Y → Z 차례로 돈다(<see cref="AnimObject.LocalMatrix"/>). Unity 내부 RotationOrder는
    /// 도는 차례 이름(OrderXYZ 0, OrderXZY 1, OrderYZX 2, OrderYXZ 3, OrderZXY 4 = Quaternion.Euler 기본, OrderZYX 5)이라 0.
    /// 축 바꾸기(y·z 뒤집기 = X축 180° 회전)는 차례를 바꾸지 않는다.
    /// 한계: Unity 편집기에서 클립을 고치면 편집기 곡선(<c>localEulerAnglesRaw</c>)에서 런타임 곡선을 다시 만들며 Transform의 차례(기본 ZXY)를 쓸 수 있다 —
    /// 한 축(보통 Z)만 돌면 차례와 관계없이 같다.
    /// </summary>
    private const int UnityRotationOrder = 0;

    /// <summary>Unity 곡선(Hermite)으로 옮길 모양: 모두 — 출렁임·통통은 <see cref="AnimCurves.FromTrack"/>가 구간 안에 키를 더 넣어 모양 그대로(프레임마다로 풀지 않음).</summary>
    private static bool UnityExact(AnimEase ease) => true;

    /// <summary>원본 스프라이트의 피벗이 오브젝트 피벗과 다를 때 SpriteRenderer를 옮겨 다는 자식 오브젝트 이름(겹치면 숫자).</summary>
    internal const string RendererChildName = "Sprite";

    /// <summary>Unity 에셋을 쓴다. 아틀라스 PNG(<c>{name}.png</c>)를 썼으면 true(모든 프레임이 원본 스프라이트를 쓰면 쓰지 않고 false).</summary>
    /// <param name="vfx">써 둔 VFX: 치킥셀 런타임(<see cref="WriteRuntimeVfx"/>)은 주인 오브젝트의 자식 노드(ChickxelVfx 컴포넌트)로, 엔진 파티클(<see cref="WriteUnityVfx"/>)은
    /// 주인 오브젝트의 맨 앞 자식 프리팹으로, 픽셀 프레임(<see cref="WritePixelVfx"/>)은 맨 위 오브젝트 아래 SpriteRenderer 오브젝트로 넣는다.</param>
    /// <param name="events">이벤트 마커 계획(<see cref="PlanEvents"/> — 없으면 null): 받는 스크립트·소리 파일을 쓰고 클립에 이벤트를, 프리팹 맨 위에 스크립트를 넣는다.</param>
    private static bool ExportUnity(List<Take> takes, string folder, string name, AnimSourceSprites? sources, List<VfxPart> vfx, EventPlan? events = null)
    {
        var eventAssets = events is null ? default : WriteUnityEvents(events, folder);
        // 프리팹 모습·스프라이트 단위는 첫 애니메이션(엔진의 기본 상태)으로
        var first = takes[0].Scene;
        double ppu = first.PixelsPerUnit > 0 ? first.PixelsPerUnit : SpriteSettings.DefaultPixelsPerUnit;
        foreach (var take in takes) take.Items = BuildTree(take.Scene, ProjectExport.CleanSpriteName);
        var items = takes[0].Items;

        // ── 원본 문서의 스프라이트(그림이 같으면 그것을 가리킴 — 피벗이 다르면 SpriteRenderer를 자식으로 옮겨 메움), 나머지는 아틀라스와 스프라이트 칸
        //    (모든 애니메이션의 그림 — 같은 그림은 하나, 옮긴 오브젝트는 같은 차이만큼 피벗을 옮겨 둠) ──
        var external = new Dictionary<(AnimObject, int), SpriteRef>();
        var shifts = new Dictionary<string, (float X, float Y)>(StringComparer.Ordinal);
        var objectShifts = new Dictionary<AnimObject, (float X, float Y)>();
        if (sources is not null)
            foreach (var item in takes.SelectMany(t => t.Items))
            {
                if (item.Object.Frames.Count == 0) continue;
                var match = shifts.TryGetValue(item.Path, out var known) ? sources.Match(item.Object, known) : sources.Match(item.Object);
                shifts.TryAdd(item.Path, (match.ShiftX, match.ShiftY));
                objectShifts[item.Object] = (match.ShiftX, match.ShiftY);
                foreach (var (f, r) in match.Frames) external[(item.Object, f)] = r;
            }
        var atlas = AnimAtlas.Build(takes.SelectMany(t => t.Items).Select(i => i.Object), pivotInKey: true,
            (o, f) => external.ContainsKey((o, f)), o => objectShifts.GetValueOrDefault(o));
        // 옮긴 SpriteRenderer를 단 자식 이름(오브젝트 경로마다 — 자식 이름과 겹치지 않게)
        var renderers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in items)
            if (shifts.TryGetValue(item.Path, out var s) && (MathF.Abs(s.X) > 0.001f || MathF.Abs(s.Y) > 0.001f))
                renderers[item.Path] = ProjectExport.Unique(new HashSet<string>(item.Children.Select(c => c.Name), StringComparer.Ordinal), RendererChildName);
        string RendererPath(Item item) => renderers.TryGetValue(item.Path, out var child) ? item.Path + "/" + child : item.Path;

        // VFX 노드 이름(엔진 파티클: 주인의 자식·옮긴 SpriteRenderer와, 픽셀 프레임: 맨 위 오브젝트의 자식과 겹치지 않게)과 그리는 차례: VFX가 있으면 오브젝트마다
        // 칸을 넓혀(2 × 한쪽에 가장 많은 VFX 렌더러 + 1) 뒤 VFX · 그림 · 앞 VFX 차례로 둔다(VFX 오브젝트는 자기 칸의 앞쪽)
        var particles = vfx.Where(p => p.Unity is not null).ToList();
        var pixels = vfx.Where(p => p.Pixels is not null).ToList();
        var runtime = vfx.Where(p => p.Runtime is not null).ToList();
        var usedNames = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var p in particles.Concat(runtime))
        {
            if (items.FirstOrDefault(i => i.Object.Id == p.OwnerId) is not { } owner) continue;
            if (!usedNames.TryGetValue(owner.Path, out var used))
            {
                usedNames[owner.Path] = used = new HashSet<string>(owner.Children.Select(c => c.Name), StringComparer.Ordinal);
                if (renderers.TryGetValue(owner.Path, out var r)) used.Add(r);
            }
            p.NodeName = ProjectExport.Unique(used, p.Effect is null ? "VFX" : ProjectExport.CleanSpriteName(p.Fx.Name));
        }
        var rootNames = new HashSet<string>(items.Where(i => i.Parent is null).Select(i => i.Name), StringComparer.Ordinal);
        foreach (var p in pixels) p.NodeName = ProjectExport.Unique(rootNames, PixelNodeName(p, ProjectExport.CleanSpriteName));
        int reserve = pixels.Count > 0 ? PixelReserve(pixels) : runtime.Count > 0 ? PixelReserve(runtime) : particles.Count == 0 ? 0 : particles.Max(p => p.Unity!.Renderers.Count);
        int stride = 2 * reserve + 1;
        // 그리는 차례: 장면처럼 깊이(첫 애니메이션 0프레임의 세계 z — 카메라 쪽이 앞) 다음 계층 차례. Unity는 정렬 순서가 z보다 먼저라 순서에 담는다.
        var rank = items.OrderBy(i => DrawDepth(first, i.Object, 0)).ThenBy(i => i.Order).Select((i, n) => (i.Object.Id, n)).ToDictionary(x => x.Id, x => x.n);
        int SpriteOrder(Item item) => rank[item.Object.Id] * stride + reserve;
        int VfxOrder(VfxPart p, Item owner) => rank[owner.Object.Id] * stride + (p.Effect is { Front: false } ? 0 : reserve + 1);
        int PixelOrder(VfxPart p) => rank[p.OwnerId] * stride + PixelSlot(pixels, p, reserve);
        int RuntimeOrder(VfxPart p) => rank[p.OwnerId] * stride + PixelSlot(runtime, p, reserve);
        var refs = new Dictionary<string, SpriteRef>();
        bool wroteAtlas = atlas.Sprites.Count > 0;
        if (wroteAtlas)
        {
            var png = Path.Combine(folder, name + PngExtension);
            WritePngIfChanged(atlas.Image, png);
            var doc = new Document(atlas.Image);
            doc.Sprite.Mode = SpriteMode.Multiple;
            doc.Sprite.PixelsPerUnit = (float)ppu;
            doc.Sprite.FilterMode = TextureFilter.Point;
            // 치킥셀 런타임의 잔상 방출기는 주인 스프라이트 픽셀을 읽으므로 Read/Write를 켬
            if (runtime.Any(UsesActor)) doc.Sprite.Readable = true;
            // 피벗: 잘라 낸 칸 기준 0~1, 아래 왼쪽 원점(칸 밖이어도 됨 — Unity Custom 피벗)
            foreach (var s in atlas.Sprites)
                doc.Slices.Add(new Slice(s.Name, s.Rect, new Pivot(s.PivotX / s.Rect.Width, 1 - s.PivotY / s.Rect.Height)));
            var metaPath = UnityMeta.GetMetaPath(png);
            UnityAssetWriter.WriteIfChanged(metaPath, UnityMeta.Generate(doc, UnityMeta.TryRead(metaPath)));
            refs = ProjectExport.SpriteRefs(png);
        }
        SpriteRef? SpriteAt(AnimScene scene, AnimObject o, int frame)
        {
            int index = FrameIndexAt(scene, o, frame);
            if (external.TryGetValue((o, index), out var r)) return r;
            return atlas.At(o, index) is { } p && refs.TryGetValue(atlas.Sprites[p.Sprite].Name, out r) ? r : null;
        }

        // ── 애니메이션마다 클립(클립에 없는 값은 프리팹 = 첫 애니메이션 값으로 돌아감) ──
        var states = new List<UnityAssetWriter.State>();
        var prefabItems = items.ToDictionary(i => i.Object.Id);
        for (int a = 0; a < takes.Count; a++)
        {
            var take = takes[a];
            var clip = UnityClip(take, a, ppu, SpriteAt, RendererPath, particles, pixels, runtime, first, prefabItems);
            if (events is not null) clip = clip with { Events = UnityClipEvents(take, events, eventAssets.Sounds) };
            var clipPath = Path.Combine(folder, take.ClipFile + ProjectExport.ClipExtension);
            var clipGuid = UnityAssetWriter.EnsureMeta(clipPath, g => UnityAssetWriter.NativeMeta(g, 7400000));
            UnityAssetWriter.WriteIfChanged(clipPath, UnityAssetWriter.GenerateClip(clip));
            states.Add(new UnityAssetWriter.State(take.Name, clipGuid));
        }

        // ── 프리팹 오브젝트(첫 애니메이션의 0프레임 모습) ──
        UnityAssetWriter.Node NodeOf(Item item)
        {
            var o = item.Object;
            float V(AnimProperty p) => o.Evaluate(p, 0);
            float rx = V(AnimProperty.RotationX), ry = -V(AnimProperty.RotationY), rz = -V(AnimProperty.RotationZ);
            const float Deg = MathF.PI / 180f;
            var q = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(
                Matrix4x4.CreateRotationX(rx * Deg) * Matrix4x4.CreateRotationY(ry * Deg) * Matrix4x4.CreateRotationZ(rz * Deg)));
            if (q.W < 0) q = Quaternion.Negate(q);
            float alpha = (float)item.SelfAndAncestors().Aggregate(1.0, (a, i) => a * Opacity(i.Object, 0));
            var sprite = o.Frames.Count > 0 ? SpriteAt(first, o, 0) : null;
            var children = item.Children.Select(NodeOf).ToList();
            bool ownRenderer = o.Frames.Count > 0;
            if (renderers.TryGetValue(item.Path, out var rendererName))
            {
                // 원본 스프라이트 피벗이 오브젝트 피벗에서 떨어진 만큼 SpriteRenderer를 옮김(오브젝트 회전·크기를 그대로 따름)
                var (sx, sy) = shifts[item.Path];
                children.Insert(0, new UnityAssetWriter.Node(rendererName, true, (float)(sx / ppu), (float)(-sy / ppu), true, sprite, SpriteOrder(item), [], Alpha: alpha));
                ownRenderer = false;
                sprite = null;
                alpha = 1;
            }
            var prefabs = particles.Where(p => p.OwnerId == o.Id).Select(p => UnityNested(p, first, ppu, VfxOrder(p, item))).ToList();
            // 치킥셀 런타임 노드: 불투명도는 그림이 있는 가장 가까운 조상(자기 포함)의 SpriteRenderer, 잔상은 효과면 주인·VFX 오브젝트면 부모의 그림
            long? RendererId(Item? of) => of is { Object.Frames.Count: > 0 } ? UnityAssetWriter.Id("renderer", RendererPath(of)) : null;
            long? alphaFrom = item.SelfAndAncestors().Select(RendererId).FirstOrDefault(id => id is not null);
            foreach (var p in runtime.Where(p => p.OwnerId == o.Id))
                children.Add(UnityRuntimeNode(p, first, ppu, RuntimeOrder(p), alphaFrom, RendererId(p.Effect is null ? item.Parent : item)));
            return new UnityAssetWriter.Node(item.Name, NodeActiveAt(first, o, 0),
                (float)(V(AnimProperty.PositionX) / ppu), (float)(-V(AnimProperty.PositionY) / ppu),
                ownRenderer, sprite, SpriteOrder(item), children,
                Z: (float)(-V(AnimProperty.PositionZ) / ppu), Rotation: q, EulerHint: new Vector3(rx, ry, rz),
                ScaleX: V(AnimProperty.ScaleX), ScaleY: V(AnimProperty.ScaleY), Alpha: alpha, Prefabs: prefabs);
        }
        var root = new UnityAssetWriter.Node(ProjectExport.CleanSpriteName(name), true, 0, 0, false, null, 0,
            [.. items.Where(i => i.Parent is null).Select(NodeOf), .. pixels.Select(p => UnityPixelNode(p, ppu, PixelOrder(p)))]);

        // ── Controller(애니메이션마다 상태 — 첫 것이 기본) → 프리팹 ──
        var controllerPath = Path.Combine(folder, name + ProjectExport.ControllerExtension);
        var controllerGuid = UnityAssetWriter.EnsureMeta(controllerPath, g => UnityAssetWriter.NativeMeta(g, 9100000));
        UnityAssetWriter.WriteIfChanged(controllerPath, UnityAssetWriter.GenerateController(name, states));

        var prefabPath = Path.Combine(folder, name + ProjectExport.PrefabExtension);
        UnityAssetWriter.EnsureMeta(prefabPath, UnityAssetWriter.PrefabMeta);
        UnityAssetWriter.WriteIfChanged(prefabPath, UnityAssetWriter.GeneratePrefab(root, ProjectExport.SpriteMaterial(prefabPath), controllerGuid, eventAssets.Script));
        return wroteAtlas;
    }

    /// <summary>
    /// 장면이 그리는 차례를 정하는 깊이(<see cref="AnimRenderer.Layout"/>과 같음): 그림이 있으면 그림 가운데, 없으면 피벗(VFX가 붙는 점)의 세계 z(프레임 <paramref name="frame"/>).
    /// </summary>
    internal static double DrawDepth(AnimScene scene, AnimObject o, int frame)
    {
        var image = o.Frames.Count > 0 ? o.FrameAt(frame, scene.Fps) : null;
        var at = image is null ? new Vector3(o.PivotX, o.PivotY, 0) : new Vector3(image.Width / 2f, image.Height / 2f, 0);
        return Vector3.Transform(at, scene.WorldMatrix(o, frame)).Z;
    }

    /// <summary>
    /// 애니메이션 하나의 클립: 위치·회전·크기 곡선, 알파, 스프라이트 바꾸기, 켜짐(그 애니메이션의 길이·되풀이), VFX(엔진 파티클 <paramref name="particles"/>·
    /// 픽셀 프레임 <paramref name="pixels"/>·치킥셀 런타임 <paramref name="runtime"/>). 알파·스프라이트는 <paramref name="rendererPath"/>(SpriteRenderer를 단 오브젝트 — 옮겨 단 자식이 있으면 그 자식)에 건다.
    /// 클립에 없는 값은 Animator(Write Defaults)가 프리팹 값(첫 애니메이션 0프레임 — <paramref name="prefab"/>: 오브젝트 id마다 첫 애니메이션의 항목)으로 되돌리므로,
    /// 이 애니메이션에서 움직이지 않아도 프리팹과 다른 값이면 고정 곡선으로 넣는다(애니메이션마다 다른 그림 태그·한 키로 정한 자리 등).
    /// </summary>
    private static UnityAssetWriter.Clip UnityClip(Take take, int action, double ppu, Func<AnimScene, AnimObject, int, SpriteRef?> spriteAt, Func<Item, string> rendererPath,
        IReadOnlyList<VfxPart> particles, IReadOnlyList<VfxPart> pixels, IReadOnlyList<VfxPart> runtime, AnimScene first, IReadOnlyDictionary<string, Item> prefab)
    {
        var scene = take.Scene;
        double fps = Fps(scene);
        int length = Length(scene);
        double end = length / fps;
        var sprites = new List<UnityAssetWriter.SpriteCurve>();
        var vectors = new List<UnityAssetWriter.VectorCurve>();
        var floats = new List<UnityAssetWriter.FloatCurve>();
        foreach (var item in take.Items)
        {
            var o = item.Object;
            var basis = prefab.GetValueOrDefault(o.Id);
            var p0 = basis?.Object;
            // 축: Unity는 y 위, 카메라가 −z에서 봄 → y·z 뒤집기(위치는 유닛으로)
            AddVector(vectors, o, p0, item.Path, UnityAssetWriter.VectorKind.Position, fps, end, 4,
                (AnimProperty.PositionX, 1 / ppu), (AnimProperty.PositionY, -1 / ppu), (AnimProperty.PositionZ, -1 / ppu));
            AddVector(vectors, o, p0, item.Path, UnityAssetWriter.VectorKind.Euler, fps, end, UnityRotationOrder,
                (AnimProperty.RotationX, 1), (AnimProperty.RotationY, -1), (AnimProperty.RotationZ, -1));
            AddVector(vectors, o, p0, item.Path, UnityAssetWriter.VectorKind.Scale, fps, end, 4,
                (AnimProperty.ScaleX, 1), (AnimProperty.ScaleY, 1), (null, 1));
            // 켜짐: 게임 오브젝트 m_IsActive(classID 1)를 키마다 끊어 바꿈(기울기 무한 = 상수). VFX 오브젝트는 남은 파티클이 사라질 때까지 켜 둠
            var active = ActiveKeys(scene, o);
            if (active is null && p0 is not null && NodeActiveAt(scene, o, 0) is var on && on != NodeActiveAt(first, p0, 0)) active = [(0, on)];
            if (active is not null)
                floats.Add(new UnityAssetWriter.FloatCurve(item.Path, "m_IsActive", 1,
                    [.. active.Select(k => new UnityAssetWriter.CurveKey((float)(k.Frame / fps), k.On ? 1 : 0, float.PositiveInfinity, float.PositiveInfinity))]));
            if (o.Frames.Count == 0) continue;

            double prefabAlpha = basis is null ? 1 : basis.SelfAndAncestors().Aggregate(1.0, (a, i) => a * Opacity(i.Object, 0));
            if (UnityAlpha(item, fps, length, end, prefabAlpha) is { } alpha)
                floats.Add(new UnityAssetWriter.FloatCurve(rendererPath(item), "m_Color.a", 212, ToUnity(alpha)));

            // 스프라이트 바꾸기: 장면 프레임마다 보이는 그림이 바뀔 때만 키, 끝 − 한 프레임에 마지막 키(PPtr 곡선 길이 = 마지막 키 + 한 샘플).
            // 바뀌지 않아도 프리팹 그림과 다르면(애니메이션마다 다른 그림 태그) 그 그림으로 고정
            if (o.Frames.Count > 1)
            {
                var keys = new List<(float Time, SpriteRef? Sprite)>();
                for (int f = 0; f < length; f++)
                {
                    var s = spriteAt(scene, o, f);
                    if (f == 0 || !Equals(s, keys[^1].Sprite)) keys.Add(((float)(f / fps), s));
                }
                if (keys.Count > 1 || (p0 is not null && !Equals(keys[0].Sprite, spriteAt(first, p0, 0))))
                {
                    float last = (float)((length - 1) / fps);
                    if (keys[^1].Time < last - 1e-6f) keys.Add((last, keys[^1].Sprite));
                    sprites.Add(new UnityAssetWriter.SpriteCurve(rendererPath(item), keys));
                }
            }
        }
        UnityVfxCurves(take, action, particles, vectors, floats);
        UnityRuntimeCurves(take, action, runtime, floats);
        var positions = new List<UnityAssetWriter.PositionCurve>();
        UnityPixelCurves(take, action, pixels, ppu, sprites, positions, floats);
        return new UnityAssetWriter.Clip(take.Name, take.Loop, (float)fps, sprites, positions, (float)end, vectors, floats);
    }

    /// <summary>
    /// 성분 셋(속성과 곱할 수 — 속성이 null이면 그 값 고정)을 한 벡터 곡선으로. 바뀌는 성분이 없으면 넣지 않는다 — 다만 고정 값이 프리팹(<paramref name="prefab"/>,
    /// 첫 애니메이션의 같은 오브젝트) 값과 다르면 고정 곡선으로 넣는다.
    /// Unity 벡터 곡선은 성분이 키 시각을 함께 쓰므로 모든 성분의 키 시각을 합치고, 없던 시각에는 곡선을 나누는 키를 넣는다(모양은 그대로).
    /// </summary>
    private static void AddVector(List<UnityAssetWriter.VectorCurve> into, AnimObject o, AnimObject? prefab, string path, UnityAssetWriter.VectorKind kind,
        double fps, double end, int rotationOrder, params (AnimProperty? Property, double Scale)[] parts)
    {
        var curves = parts.Select(c =>
        {
            if (c.Property is not { } p || Moving(o, p, UnityExact, shapes: true) is not { } track) return null;
            var keys = AnimCurves.Map(AnimCurves.Clip(AnimCurves.FromTrack(track, fps), end), c.Scale);
            return AnimCurves.IsFlat(keys) ? null : keys;
        }).ToArray();
        if (curves.All(c => c is null)
            && (prefab is null || parts.All(c => c.Property is not { } p || Math.Abs(o.Evaluate(p, 0) - prefab.Evaluate(p, 0)) * Math.Abs(c.Scale) < 1e-7))) return;
        var full = parts.Select((c, i) => curves[i] ?? AnimCurves.Constant(c.Property is { } p ? o.Evaluate(p, 0) * c.Scale : c.Scale)).ToArray();
        var times = AnimCurves.UnionTimes(full);
        var xyz = full.Select(c => ToUnity(AnimCurves.Resample(c, times))).ToArray();
        into.Add(new UnityAssetWriter.VectorCurve(path, kind, xyz[0], xyz[1], xyz[2], rotationOrder));
    }

    /// <summary>
    /// SpriteRenderer 알파 곡선(움직이지 않고 프리팹 알파 <paramref name="prefabAlpha"/>와 같으면 null — 프리팹 색에 고정 값). Unity 알파는 부모를 따르지 않아 조상 불투명도를 곱한다:
    /// 조상이 모두 고정이고 자기 키가 0~1 안이면 키 곡선 그대로 곱하고(정확), 아니면 프레임마다 값을 직선으로 이은 곡선(한 직선 위 키는 뺌).
    /// </summary>
    private static List<HermiteKey>? UnityAlpha(Item item, double fps, int length, double end, double prefabAlpha)
    {
        var chain = item.SelfAndAncestors().ToList();
        bool ancestorsMove = chain.Skip(1).Any(a => Moving(a.Object, AnimProperty.Opacity, UnityExact, shapes: true) is not null);
        var own = Moving(item.Object, AnimProperty.Opacity, UnityExact, shapes: true);
        double k = chain.Skip(1).Aggregate(1.0, (a, i) => a * Opacity(i.Object, 0));
        List<HermiteKey> keys;
        if (!ancestorsMove && own is null) keys = AnimCurves.Constant(k * Opacity(item.Object, 0));
        else if (!ancestorsMove && k > 0 && OpacityInRange(own!)) keys = AnimCurves.Map(AnimCurves.Clip(AnimCurves.FromTrack(own!, fps), end), k);
        else keys = AnimCurves.Sampled(f => chain.Aggregate(1.0, (a, i) => a * Opacity(i.Object, f)), length, fps);
        return AnimCurves.IsFlat(keys) && Math.Abs(keys[0].Value - prefabAlpha) < 1e-6 ? null : keys;
    }

    private static List<UnityAssetWriter.CurveKey> ToUnity(IReadOnlyList<HermiteKey> keys)
        => keys.Select(k => new UnityAssetWriter.CurveKey((float)k.Time, (float)k.Value, (float)k.InSlope, (float)k.OutSlope)).ToList();
}
