using System.Numerics;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Scene3D;

/// <summary>3D 모델에서 뽑을 프레임.</summary>
public enum ModelFrameMode
{
    /// <summary>지금 자세 한 장.</summary>
    Still,
    /// <summary>한 바퀴 돌려 보기: 가로 각도를 프레임마다 360°/프레임 수씩 더한다(8방향 스프라이트 등).</summary>
    Turntable,
    /// <summary>모델에 든 애니메이션 하나를 초당 프레임 수대로.</summary>
    Animation,
}

/// <summary>프레임 뽑기 설정(<see cref="ModelFrames"/>).</summary>
public sealed record ModelFrameOptions
{
    public ModelFrameMode Mode { get; init; } = ModelFrameMode.Still;
    /// <summary>돌려 보기 프레임 수(방향 수).</summary>
    public int TurntableFrames { get; init; } = 8;
    /// <summary>애니메이션 번호(<see cref="ModelScene.Animations"/>).</summary>
    public int Animation { get; init; }
    public double Fps { get; init; } = 12;
    /// <summary>애니메이션에서 뽑을 최대 프레임 수(길면 앞쪽만).</summary>
    public int MaxFrames { get; init; } = 120;
    /// <summary>
    /// 애니메이션을 몇 방향에서 뽑을지(1 = 지금 보는 방향만, 8 = 8방향 걷기 시트). 방향마다 같은 자세를 가로 각도만 360°/방향 수씩 돌려 그리고,
    /// 프레임은 방향끼리 모아 잇는다(방향 0의 모든 프레임, 방향 1의 모든 프레임 …).
    /// </summary>
    public int Directions { get; init; } = 1;
    /// <summary>
    /// 애니메이션 한 번을 몇 장으로 나눌지(0 = <see cref="Fps"/>대로). 되풀이 동작은 끝이 처음과 겹치지 않게, 한 번 하는 동작(공격 등)은 마지막 자세까지 들게 고르게 나눈다.
    /// </summary>
    public int CycleFrames { get; init; }
    /// <summary>애니메이션이 앞으로 나아간 만큼을 고르게 되돌려 제자리에서 움직이게 한다(위아래 들썩임·좌우 흔들림은 그대로 — <see cref="ModelFrames.Travel"/>).</summary>
    public bool InPlace { get; init; }
    /// <summary>한 장·돌려 보기의 프레임 길이(ms).</summary>
    public int StillDurationMs { get; init; } = 100;

    public const int MaxTurntableFrames = 64;
    public const int MaxDirections = 16;
    public const int MaxCycleFrames = 64;
    public const int MaxFramesLimit = 1000;
    public const double MinFps = 1, MaxFps = 60;
}

/// <summary>프레임 하나: 애니메이션 번호(−1 = 쉬는 자세)·시각(초)·더할 가로 각도(도)·방향 번호(<see cref="ModelFrameOptions.Directions"/>)·모델을 옮길 거리(월드, 제자리 걷기).</summary>
public readonly record struct ModelFrame(int Animation, float Time, float YawOffset, int Direction = 0, Vector3 Shift = default);

/// <summary>
/// 3D 모델을 프레임 그림들로: 설정에서 프레임 목록을 만들고(<see cref="Plan"/>), 모든 프레임 자세를 합친 범위에 카메라를 맞춰(프레임마다 크기·자리가 흔들리지 않게) 그린다.
/// </summary>
public static class ModelFrames
{
    /// <summary>설정대로 뽑을 프레임들(애니메이션이 없거나 번호가 틀리면 쉬는 자세 한 장).</summary>
    public static IReadOnlyList<ModelFrame> Plan(ModelScene scene, ModelFrameOptions o)
    {
        switch (o.Mode)
        {
            case ModelFrameMode.Turntable:
            {
                int n = Math.Clamp(o.TurntableFrames, 1, ModelFrameOptions.MaxTurntableFrames);
                var frames = new ModelFrame[n];
                for (int i = 0; i < n; i++) frames[i] = new ModelFrame(-1, 0, 360f * i / n);
                return frames;
            }
            case ModelFrameMode.Animation when o.Animation >= 0 && o.Animation < scene.Animations.Count:
            {
                var times = Times(scene, o);
                int dirs = Math.Clamp(o.Directions, 1, ModelFrameOptions.MaxDirections);
                float duration = scene.Animations[o.Animation].Duration;
                var travel = o.InPlace && duration > 0 ? Travel(scene, o.Animation) : Vector3.Zero;
                var frames = new ModelFrame[dirs * times.Length];
                for (int d = 0; d < dirs; d++)
                    for (int i = 0; i < times.Length; i++)
                        frames[d * times.Length + i] = new ModelFrame(o.Animation, times[i], 360f * d / dirs, d, travel == Vector3.Zero ? default : travel * (-times[i] / duration));
                return frames;
            }
            default:
                return [new ModelFrame(-1, 0, 0)];
        }
    }

    /// <summary>한 방향에서 뽑을 시각(초)들.</summary>
    private static float[] Times(ModelScene scene, ModelFrameOptions o)
    {
        float duration = scene.Animations[o.Animation].Duration;
        // 자세 하나뿐인 애니메이션은 몇 장으로 나눠도 같은 그림이라 한 장만
        if (!(duration > 0)) return [0];
        int max = Math.Clamp(o.MaxFrames, 1, ModelFrameOptions.MaxFramesLimit);
        if (o.CycleFrames > 0)
        {
            int count = CycleCount(o);
            // 되풀이 동작의 끝 시각은 첫 프레임과 같은 자세라 넣지 않는다. 한 번 하는 동작은 끝 자세가 있어야 끝난 것으로 보인다.
            // (한 번 하는 공격도 처음 자세로 돌아오면 끝 자세가 첫 장과 겹치므로 넣지 않는다)
            bool same = scene.Animations[o.Animation].Repeats == true || Returns(scene, scene.Animations[o.Animation], o.Animation);
            int steps = count > 1 && !same ? count - 1 : count;
            var even = new float[count];
            for (int i = 0; i < count; i++) even[i] = (float)((double)duration * i / steps);
            // 반올림으로 끝 시각에 못 미치면 끝에서 한 번에 바뀌는(STEP) 자세가 빠진다
            if (steps == count - 1) even[^1] = duration;
            return even;
        }
        double fps = Math.Clamp(o.Fps, ModelFrameOptions.MinFps, ModelFrameOptions.MaxFps);
        // 끝 시각은 첫 시각과 같은 자세인 경우가 많아(되풀이 애니메이션) 넣지 않는다.
        int n = Math.Min(Math.Max(1, (int)Math.Ceiling(duration * fps - 1e-6)), max);
        var times = new float[n];
        for (int i = 0; i < n; i++) times[i] = (float)(i / fps);
        return times;
    }

    /// <summary>
    /// 되풀이 동작인지: 정해져 있으면(<see cref="ModelAnimation.Repeats"/>) 그대로, 아니면 마지막 자세가 처음으로 돌아오는지
    /// (수평 이동은 앞으로 나아가는 걷기가 있어 보지 않음).
    /// </summary>
    public static bool Loops(ModelScene scene, int animation)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if ((uint)animation >= (uint)scene.Animations.Count) return false;
        var clip = scene.Animations[animation];
        return clip.Repeats ?? Returns(scene, clip, animation);
    }

    /// <summary>마지막 자세가 처음 자세와 같은지(모든 회전 키의 처음·끝이 <see cref="LoopAngle"/>° 안에서 같고 높이도 제자리로).</summary>
    private static bool Returns(ModelScene scene, ModelAnimation clip, int animation)
    {
        double limit = Math.Cos(LoopAngle * Math.PI / 360);
        foreach (var c in clip.Channels)
        {
            if (c.Path != AnimationPath.Rotation || c.Times.Length < 2) continue;
            bool cubic = c.Interpolation == AnimationInterpolation.CubicSpline;
            int stride = cubic ? 12 : 4, at = cubic ? 4 : 0, last = (c.Times.Length - 1) * stride + at;
            if (c.Values.Length < last + 4) continue;
            var a = new Quaternion(c.Values[at], c.Values[at + 1], c.Values[at + 2], c.Values[at + 3]);
            var b = new Quaternion(c.Values[last], c.Values[last + 1], c.Values[last + 2], c.Values[last + 3]);
            float length = a.Length() * b.Length();
            // 두 회전 사이 각 θ는 |a·b| = cos(θ/2)
            if (length > 1e-12f && Math.Abs(Quaternion.Dot(a, b)) / length < limit) return false;
        }
        var movers = clip.Channels.Where(c => c.Path == AnimationPath.Translation && c.Times.Length > 1 && (uint)c.Node < (uint)scene.Nodes.Count).Select(c => c.Node).ToList();
        if (movers.Count == 0) return true;
        var (first, final) = (ModelPose.NodeWorlds(scene, animation), ModelPose.NodeWorlds(scene, animation, clip.Duration));
        float size = first.Max(m => m.M42) - first.Min(m => m.M42);
        return movers.All(i => MathF.Abs(final[i].M42 - first[i].M42) <= MathF.Max(0.01f * size, 1e-3f));
    }

    private const double LoopAngle = 4;

    /// <summary>애니메이션 한 번 동안 바닥을 따라 나아간 거리(월드, 위아래 성분은 0): 엉덩이 뼈(없으면 이동 키가 있는 가장 위 노드)의 처음 → 끝.</summary>
    public static Vector3 Travel(ModelScene scene, int animation)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if ((uint)animation >= (uint)scene.Animations.Count) return Vector3.Zero;
        var clip = scene.Animations[animation];
        var moving = clip.Channels.Where(c => c.Path == AnimationPath.Translation && c.Times.Length > 1 && (uint)c.Node < (uint)scene.Nodes.Count).Select(c => c.Node).ToList();
        if (moving.Count == 0) return Vector3.Zero;
        int Depth(int i)
        {
            int d = 0;
            for (int k = scene.Nodes[i].Parent; (uint)k < (uint)scene.Nodes.Count && d < scene.Nodes.Count; k = scene.Nodes[k].Parent) d++;
            return d;
        }
        int node = HumanoidRetarget.HipsOf(scene) ?? moving.MinBy(Depth);
        var move = ModelPose.NodeWorlds(scene, animation, clip.Duration)[node].Translation - ModelPose.NodeWorlds(scene, animation)[node].Translation;
        move.Y = 0;
        return float.IsFinite(move.X) && float.IsFinite(move.Z) ? move : Vector3.Zero;
    }

    private static int CycleCount(ModelFrameOptions o)
        => Math.Clamp(o.CycleFrames, 1, ModelFrameOptions.MaxCycleFrames);

    /// <summary>한 번에 그릴 수 있는 픽셀 수의 상한(32비트 그림으로 1GiB) — 방향 수를 곱해 메모리가 넘치지 않게 그리기 전에 막는다.</summary>
    public const long MaxTotalPixels = 1L << 28;

    /// <summary>이 크기·프레임 수가 <see cref="MaxTotalPixels"/>를 넘는지.</summary>
    public static bool TooLarge(int width, int height, int frames) => (long)width * height * frames > MaxTotalPixels;

    /// <summary><see cref="TooLarge"/>일 때 보일 글.</summary>
    public static string TooLargeMessage(int width, int height, int frames) => CoreStrings.FormatModelFrames_TooLarge(frames: frames, width: width, height: height);

    /// <summary>프레임 하나의 길이(ms — 장 수로 나눈 애니메이션은 평균, 정확한 값은 <see cref="DurationsMs"/>).</summary>
    public static int DurationMs(ModelScene? scene, ModelFrameOptions o)
    {
        if (o.Mode != ModelFrameMode.Animation) return Math.Max(1, o.StillDurationMs);
        if (o.CycleFrames > 0 && scene is not null && (uint)o.Animation < (uint)scene.Animations.Count && scene.Animations[o.Animation].Duration is > 0 and var duration)
            return Math.Max(1, (int)Math.Round(1000.0 * duration / CycleCount(o)));
        return Math.Max(1, (int)Math.Round(1000 / Math.Clamp(o.Fps, ModelFrameOptions.MinFps, ModelFrameOptions.MaxFps)));
    }

    /// <summary>프레임마다의 길이(ms). 장 수로 나눈 애니메이션은 반올림 오차가 쌓이지 않게 나눠, 한 방향의 합이 애니메이션 길이와 같다.</summary>
    public static int[] DurationsMs(ModelScene scene, ModelFrameOptions o, IReadOnlyList<ModelFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(frames);
        var result = new int[frames.Count];
        Array.Fill(result, DurationMs(scene, o));
        if (o.Mode != ModelFrameMode.Animation || o.CycleFrames <= 0 || (uint)o.Animation >= (uint)scene.Animations.Count) return result;
        double total = 1000.0 * scene.Animations[o.Animation].Duration;
        int n = CycleCount(o);
        if (total < n) return result;
        for (int i = 0; i < result.Length; i++)
            result[i] = (int)(Math.Round((i % n + 1) * total / n) - Math.Round(i % n * total / n));
        return result;
    }

    /// <summary>
    /// 방향마다 하나씩 붙일 프레임 태그(방향이 하나면 없음): 이름 = <paramref name="clip"/>_방향(<see cref="DirectionName"/>) — 소문자라 플레이 테스트가 "walk_left"처럼 그대로 찾는다.
    /// <paramref name="yaw"/>는 캐릭터의 정면에서 잰 카메라 각도(<see cref="ViewYaw"/>).
    /// </summary>
    public static IReadOnlyList<AnimationTag> Tags(IReadOnlyList<ModelFrame> frames, float yaw, string clip, bool loop = true)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0 || frames[^1].Direction == 0) return [];
        var tags = new List<AnimationTag>();
        for (int from = 0; from < frames.Count;)
        {
            int to = from;
            while (to + 1 < frames.Count && frames[to + 1].Direction == frames[from].Direction) to++;
            string direction = DirectionName(yaw + frames[from].YawOffset);
            tags.Add(new AnimationTag(string.IsNullOrWhiteSpace(clip) ? direction : clip.Trim().ToLowerInvariant() + "_" + direction, from, to) { Loop = loop });
            from = to + 1;
        }
        return tags;
    }

    /// <summary>
    /// 캐릭터의 정면에서 잰 카메라 가로 각도: 사람 뼈대면 몸이 보는 쪽을 빼고, 아니면 glTF 규칙대로 +Z를 정면으로 본다.
    /// </summary>
    public static float ViewYaw(ModelScene scene, float yaw)
        => yaw - (HumanoidRetarget.FacingOf(scene) ?? 0);

    private static readonly string[] Compass = ["down", "down_left", "left", "up_left", "up", "up_right", "right", "down_right"];

    /// <summary>
    /// 정면에서 잰 카메라 가로 각도에서 캐릭터가 화면에서 보는 쪽: 0° = down(정면), 90° = left(화면 왼쪽), 180° = up(뒷모습), 270° = right(플레이 테스트의 이름 규칙 — <see cref="Play.AnimationSelector"/>). 45° 칸에서 5° 넘게 벗어나면 각도(예: "023" — 좌우가 조금 다른 뼈대의 정면도 down으로 읽히게 5°는 봐줌).
    /// </summary>
    public static string DirectionName(float yaw)
    {
        double a = ((yaw % 360) + 360) % 360, step = Math.Round(a / 45);
        return Math.Abs(a - step * 45) <= 5 ? Compass[(int)step % 8] : ((int)Math.Round(a, MidpointRounding.AwayFromZero) % 360).ToString("000", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>프레임들의 자세(같은 애니메이션·시각은 한 번만 계산 — 돌려 보기는 쉬는 자세 하나).</summary>
    public static PosedMesh[] Pose(ModelScene scene, IReadOnlyList<ModelFrame> frames, CancellationToken ct = default)
    {
        var poses = new PosedMesh[frames.Count];
        var cache = new Dictionary<(int, float, Vector3), PosedMesh>();
        for (int i = 0; i < frames.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var key = (frames[i].Animation, frames[i].Time, frames[i].Shift);
            if (!cache.TryGetValue(key, out var pose)) cache[key] = pose = Shifted(ModelPose.Pose(scene, frames[i].Animation, frames[i].Time), frames[i].Shift);
            poses[i] = pose;
        }
        return poses;
    }

    private static PosedMesh Shifted(PosedMesh mesh, Vector3 shift)
        => shift == Vector3.Zero ? mesh : new PosedMesh([.. mesh.Primitives.Select(p => p with { Positions = Array.ConvertAll(p.Positions, v => v + shift) })]);

    /// <summary>자세들을 모두 담는 범위.</summary>
    public static ModelBounds Fit(IEnumerable<PosedMesh> poses)
    {
        var fit = ModelBounds.Empty;
        foreach (var p in poses) fit = fit.Union(ModelRenderer.Bounds(p));
        return fit;
    }

    /// <summary>
    /// 프레임을 모두 그린다(<paramref name="progress"/> = 끝낸 프레임 수). 돌려 보기는 프레임마다 <see cref="ModelRenderSettings.Yaw"/>에 그 프레임의 각도를 더한다.
    /// 카메라는 <paramref name="fit"/>(null이면 모든 자세를 담는 범위 — <see cref="Fit"/>)에 맞춘다.
    /// 다듬기는 모두 그린 뒤: 반투명 없애기 → 색 줄이기(모든 프레임의 픽셀로 만든 팔레트 하나를 함께 씀 — 프레임마다 색이 흔들리지 않게) → 외톨이 픽셀 없애기 → 볼록한 모서리 밝은 선 → 외곽선(애니메이션이면 명암 흔들림 막기·한 프레임 선 지우기도)
    /// (자리는 프레임마다 그릴 때 찾아 두고 깊이·법선 층은 버려, 프레임이 많아도 메모리는 그림 수만큼).
    /// </summary>
    public static DecodedAnimation Render(ModelScene scene, ModelRenderSettings settings, ModelFrameOptions options, IProgress<int>? progress = null,
        CancellationToken ct = default, ModelBounds? fit = null)
    {
        var frames = Plan(scene, options);
        if (TooLarge(settings.Width, settings.Height, frames.Count))
            throw new InvalidDataException(TooLargeMessage(settings.Width, settings.Height, frames.Count));
        var poses = Pose(scene, frames, ct);
        var bounds = fit ?? Fit(poses);
        var images = new PixelImage[frames.Count];
        var outlines = settings.HasOutline ? new int[frames.Count][] : null;
        // 명암 흔들림 막기·한 프레임 선 지우기는 이어진 자세(애니메이션)에서만 — 돌려 보기는 프레임마다 보는 방향이 달라 같은 픽셀끼리 이을 수 없다.
        bool animation = options.Mode == ModelFrameMode.Animation;
        var outerOutlines = outlines != null && animation && settings.StableLines ? new int[frames.Count][] : null;
        var highlights = settings.EdgeHighlight > 0 ? new int[frames.Count][] : null;
        byte[]? bands = null;
        for (int i = 0; i < frames.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            // 방향이 바뀌면 앞 프레임의 명암 띠를 잇지 않는다(보는 방향이 달라 같은 픽셀이 아님).
            if (i > 0 && frames[i].Direction != frames[i - 1].Direction) bands = null;
            var layers = ModelRenderer.RenderLayers(poses[i], settings with { Yaw = settings.Yaw + frames[i].YawOffset }, bounds, animation ? bands : null, ct);
            bands = layers.ShadeBands;
            images[i] = layers.Image;
            if (outlines != null) outlines[i] = ModelPixelPass.FindOutline(layers, settings);
            if (outerOutlines != null) outerOutlines[i] = ModelPixelPass.FindOutline(layers, ModelPixelPass.OuterOnly(settings));
            if (highlights != null) highlights[i] = ModelPixelPass.FindHighlights(layers);
            progress?.Report(i + 1);
        }
        if (outerOutlines != null)
            for (int from = 0; from < frames.Count;)
            {
                int to = from;
                while (to < frames.Count && frames[to].Direction == frames[from].Direction) to++;
                ModelPixelPass.DropFlickerLines(outlines![from..to], outerOutlines[from..to], images[0].Width, images[0].Height, Loops(scene, options.Animation)).CopyTo(outlines, from);
                from = to;
            }
        if (settings.HardAlpha)
            foreach (var image in images)
            {
                ct.ThrowIfCancellationRequested();
                ModelPixelPass.HardAlpha(image);
            }
        if (settings.Colors > 0)
        {
            ct.ThrowIfCancellationRequested();
            ModelPixelPass.Remap(images, ModelPixelPass.Palette(images, settings.Colors), ct);
            if (settings.RemoveStrayPixels)
                foreach (var image in images)
                {
                    ct.ThrowIfCancellationRequested();
                    ModelPixelPass.RemoveStrayPixels(image);
                }
        }
        if (highlights != null)
            for (int i = 0; i < images.Length; i++) ModelPixelPass.PaintHighlights(images[i], highlights[i], settings.EdgeHighlight);
        if (outlines != null)
            for (int i = 0; i < images.Length; i++)
            {
                ct.ThrowIfCancellationRequested();
                ModelPixelPass.PaintOutline(images[i], outlines[i], settings);
            }
        string clip = animation && (uint)options.Animation < (uint)scene.Animations.Count ? scene.Animations[options.Animation].TagName : "";
        return new DecodedAnimation(images[0].Width, images[0].Height, images, DurationsMs(scene, options, frames)) { Tags = Tags(frames, ViewYaw(scene, settings.Yaw), clip, !animation || Loops(scene, options.Animation)) };
    }
}
