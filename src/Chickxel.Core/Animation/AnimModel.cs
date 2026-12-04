using System.Drawing;
using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.Core.Animation;

/// <summary>
/// 3D 오브젝트의 그림 프레임 하나: 문서 프레임의 3D 변형과, 레이어 그림 왼쪽 위가 오브젝트 그림(<see cref="AnimObject.Frames"/>)에서 놓인 자리,
/// 그 문서 프레임에서 3D 셀을 지워 안 보이는지(<paramref name="Hidden"/> — 돌려도 그리지 않음).
/// </summary>
public readonly record struct AnimModelPose(ModelTransform Transform, int X, int Y, bool Hidden = false);

/// <summary>
/// 3D 레이어에서 넣어 온 오브젝트의 모델: 오브젝트 자기 회전(X·Y·Z)은 그림 평면을 기울이지 않고 모델을 그만큼 돌려 다시 그린다(픽셀이 비틀리지 않음).
/// 회전이 모두 0이면 넣어 온 그림(<see cref="AnimObject.Frames"/> — 레이어 효과 포함)을 그대로 쓴다. 위치·크기·불투명도·부모는 2D 그림과 같다.
/// </summary>
public sealed class AnimModel(ModelObject model, Size size, IReadOnlyList<AnimModelPose> poses)
{
    private const int CacheLimit = 512;
    private readonly Dictionary<(int Pose, Vector3 Rotation, float PivotX, float PivotY), (PixelImage Image, int X, int Y)> _cache = new();

    public ModelObject Model { get; } = model;
    /// <summary>레이어 그림 크기(모델을 그리는 크기).</summary>
    public Size Size { get; } = size;
    /// <summary>오브젝트 그림 프레임마다(같은 차례·같은 수).</summary>
    public IReadOnlyList<AnimModelPose> Poses { get; } = poses;

    /// <summary>회전이 모두 0인지(넣어 온 그림을 그대로 씀).</summary>
    public static bool IsUnrotated(Vector3 rotation) => rotation == Vector3.Zero;

    /// <summary>
    /// 그림 프레임 <paramref name="pose"/>의 모델을 오브젝트 회전 <paramref name="rotation"/>(도, 장면 축 — x 오른쪽·y 아래·z 보는 사람 쪽)만큼
    /// 피벗(<paramref name="pivotX"/>, <paramref name="pivotY"/> — 오브젝트 그림 픽셀)둘레로 돌려 그린 그림과, 그 왼쪽 위의 오브젝트 그림 좌표(투명 가장자리는 잘라 냄).
    /// 같은 값은 다시 그리지 않는다(아무 스레드에서나).
    /// </summary>
    public (PixelImage Image, int X, int Y) Render(int pose, Vector3 rotation, float pivotX, float pivotY)
    {
        pose = Math.Clamp(pose, 0, Poses.Count - 1);
        rotation = new Vector3(MathF.Round(rotation.X, 2), MathF.Round(rotation.Y, 2), MathF.Round(rotation.Z, 2));
        var key = (pose, rotation, pivotX, pivotY);
        lock (_cache)
            if (_cache.TryGetValue(key, out var hit)) return hit;
        var p = Poses[pose];
        if (p.Hidden) return (new PixelImage(1, 1), p.X, p.Y);
        var (image, m) = Model.RenderOverflow(Rotated(p, rotation, pivotX - p.X, pivotY - p.Y), Size);
        var shown = image.GetOpaqueBounds();
        var result = shown.IsEmpty
            ? (new PixelImage(1, 1), p.X, p.Y)
            : (image.Crop(shown), p.X - m + shown.X, p.Y - m + shown.Y);
        lock (_cache)
        {
            if (_cache.Count >= CacheLimit) _cache.Clear();
            _cache[key] = result;
        }
        return result;
    }

    /// <summary>
    /// 문서 변형 뒤에 장면 회전을 더한 변형: Y는 세상 위쪽 축(+Y) 둘레로 제자리 돌기(카메라가 내려다봐도 기울지 않음),
    /// X는 화면 가로축, Z는 보는 방향 축(그림처럼 화면 안에서 돎) — Y, X, Z 차례로 돈다.
    /// 회전 중심은 레이어 그림의 (<paramref name="cx"/>, <paramref name="cy"/>) 픽셀이 비친 자리(깊이는 모델 회전 중심과 같음 — 애니메이션 피벗을 축으로 돔).
    /// </summary>
    private ModelTransform Rotated(AnimModelPose pose, Vector3 rotation, float cx, float cy)
    {
        const float Deg = MathF.PI / 180f;
        var t = Model.PixelAligned(pose.Transform, Size);
        var (right, up, back, ppu) = Model.ScreenAxes(Size);
        // 장면 축(행 벡터): x → 오른쪽, y(아래) → −위, z(보는 사람 쪽) → 카메라 쪽. 모델 공간 회전 = Bᵀ·R·B
        var basis = Basis(right, up, back);
        var screenTurn = Matrix4x4.CreateRotationX(rotation.X * Deg) * Matrix4x4.CreateRotationZ(rotation.Z * Deg);
        // Y: 같은 축 짜임에서 위를 세상 +Y로 세운 틀(카메라를 수평으로 둔 것)로 돌려 방향은 그대로(내려다보지 않을 때는 예전과 같음)
        var level = Vector3.Normalize(right - Vector3.Dot(right, Vector3.UnitY) * Vector3.UnitY) is { } r0 && float.IsFinite(r0.X)
            ? Basis(r0, Vector3.UnitY, Vector3.Cross(r0, Vector3.UnitY))
            : basis;
        var r = Matrix4x4.Transpose(level) * Matrix4x4.CreateRotationY(rotation.Y * Deg) * level
            * Matrix4x4.Transpose(basis) * screenTurn * basis;
        var q = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(r));
        // 회전 중심: 모델 회전 중심이 비친 픽셀에서 피벗 픽셀까지 화면 축으로 옮긴 자리
        var p = Model.PivotPoint;
        var shown = Model.ProjectPivot(pose.Transform, Size);
        var center = p + t.Position + (right * (cx - shown.X) - up * (cy - shown.Y)) / ppu;
        // (v − p)·L·R + p + T′ = ((v − p)·L + p + T − c)·R + c
        var position = Vector3.Transform(p + t.Position - center, q) + center - p;
        return (t with { Position = position }).WithOrientation(Quaternion.Concatenate(t.Orientation, q));
    }

    /// <summary>모델 공간 → 장면 축(x 오른쪽, y 아래, z 보는 사람 쪽) 바꾸는 행렬(행 = 각 장면 축의 모델 공간 방향).</summary>
    private static Matrix4x4 Basis(Vector3 right, Vector3 up, Vector3 back)
        => new(right.X, right.Y, right.Z, 0, -up.X, -up.Y, -up.Z, 0, back.X, back.Y, back.Z, 0, 0, 0, 0, 1);
}

/// <summary>
/// 게임 엔진 내보내기용: 돌리는 3D 오브젝트마다 장면 프레임마다 모델을 돌려 그린 그림을 그림 프레임으로 굳히고(그림 애니메이션 키가 프레임마다 고름)
/// 자기 회전을 뺀 사본 — 엔진에서도 무대와 같은 모습. 돌리는 3D 오브젝트가 없으면 장면 그대로.
/// </summary>
internal static class AnimModelBake
{
    private static readonly AnimProperty[] Rotations = [AnimProperty.RotationX, AnimProperty.RotationY, AnimProperty.RotationZ];

    public static AnimScene Baked(AnimScene scene)
    {
        if (!scene.Objects.Any(Turns)) return scene;
        var copy = scene.Clone();
        int length = Math.Max(1, scene.Length);
        foreach (var o in copy.Objects)
            if (Turns(o)) Bake(o, copy.Fps, length);
        return copy;
    }

    private static bool Turns(AnimObject o) => o.Model is not null && o.Frames.Count > 0 && Rotations.Any(p => o.BaseValue(p) != 0 || o.TrackOf(p) is not null);

    private static void Bake(AnimObject o, int fps, int length)
    {
        var drawn = Enumerable.Range(0, length).Select(f => o.DrawnAt(f, fps)).ToList();
        var area = drawn.Select(d => new Rectangle(d.X, d.Y, d.Image.Width, d.Image.Height)).Aggregate(Rectangle.Union);
        o.Frames.Clear();
        foreach (var (image, x, y, _) in drawn)
        {
            var frame = new PixelImage(area.Width, area.Height);
            frame.Blit(image, x - area.X, y - area.Y);
            o.Frames.Add(frame);
        }
        o.FrameDurations.Clear();
        o.FrameDurations.AddRange(Enumerable.Repeat(Math.Max(1, (int)Math.Round(1000.0 / Math.Max(1, fps))), length));
        o.Tags.Clear();
        var clip = new AnimTrack();
        for (int f = 0; f < length; f++) clip.Set(new AnimKey(f, 0, AnimEase.Linear, new AnimClip(AnimClipKind.Frame, From: f)));
        o.Tracks[AnimProperty.Clip] = clip;
        foreach (var p in Rotations)
        {
            o.Tracks.Remove(p);
            o.Values.Remove(p);
        }
        o.PivotX -= area.X;
        o.PivotY -= area.Y;
        o.Model = null;
    }
}
