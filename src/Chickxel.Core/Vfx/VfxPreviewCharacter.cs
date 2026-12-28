using System.Collections.Concurrent;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>마을 병아리가 보는 쪽(시트의 줄 차례).</summary>
public enum VfxFacing { South, East, North, West }

/// <summary>
/// VFX 미리보기의 대상 인물 = 치킥셀 마을의 기본 병아리(<c>Vfx/Assets/village-chick.png</c>, 16×14 칸 6×4 — 줄 = 남·동·북·서, 칸 0 = 서 있기, 1~4 = 걷기, 5 = 눈 깜빡임).
/// 중심점은 발밑 가운데(칸 아래 가운데). 마을처럼 걸은 거리 2px마다 걷기 그림이 한 칸 넘어간다(빠르기를 바꿔도 발이 맞음).
/// 움직임 미리보기(<see cref="VfxMotion"/>)의 지금 그림(<see cref="Frame"/>)을 골라 잔상·미리보기 대상으로 준다. 회전은 늘 0(병아리는 길을 따라 돌지 않음).
/// </summary>
public static class VfxPreviewCharacter
{
    public const int FrameWidth = 16, FrameHeight = 14;
    /// <summary>걷기 그림 한 칸 = 걸은 거리(px).</summary>
    public const double StepPixels = 2;
    /// <summary>손: 발밑 가운데에서 보는 쪽으로 3px, 위로 6px(마을의 칼 휘두르기와 같은 자리).</summary>
    public const double HandX = 3, HandY = 6;
    /// <summary>이보다 느리면(px/s) 서 있는 그림.</summary>
    private const double MovingSpeed = 2;
    /// <summary>휘두르기 그림을 나눠 담는 각도 칸(°).</summary>
    private const double AngleStep = 2;

    private static readonly Lazy<VfxActorFrame[]> Poses = new(() =>
    {
        const string name = "Chickxel.Vfx.village-chick.png";
        using var stream = typeof(VfxPreviewCharacter).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException(name);
        var sheet = PngIO.Load(stream);
        var frames = new VfxActorFrame[4 * 6];
        for (int row = 0; row < 4; row++)
            for (int col = 0; col < 6; col++)
            {
                var img = new PixelImage(FrameWidth, FrameHeight);
                img.Composite(sheet, -col * FrameWidth, -row * FrameHeight);
                frames[row * 6 + col] = new VfxActorFrame(img, FrameWidth / 2.0, FrameHeight, 0, 1, 1);
            }
        return frames;
    });

    private static readonly ConcurrentDictionary<(VfxPreviewProp Prop, int Angle, int Reach), VfxActorFrame> Swings = new();

    /// <summary>보는 쪽·그림 칸(0 = 서 있기, 1~4 = 걷기, 5 = 깜빡임)의 병아리(중심점 = 발밑 가운데).</summary>
    public static VfxActorFrame Pose(VfxFacing facing, int pose) => Poses.Value[(int)facing * 6 + Math.Clamp(pose, 0, 5)];

    /// <summary>걸은 거리(px)의 걷기 그림 칸(1~4): 마을처럼 2px마다 한 칸.</summary>
    public static int WalkPose(double distance) => 1 + (int)(Math.Floor(Math.Max(0, distance) / StepPixels) % 4);

    /// <summary>나아가는 방향(px/s, y 위 +)으로 보는 쪽: 옆으로 더 많이 가면 동·서, 아니면 위 = 북(뒷모습)·아래 = 남. 거의 서 있으면 동.</summary>
    public static VfxFacing FacingOf(double vx, double vy)
    {
        if (vx * vx + vy * vy < MovingSpeed * MovingSpeed) return VfxFacing.East;
        if (Math.Abs(vx) >= Math.Abs(vy)) return vx < 0 ? VfxFacing.West : VfxFacing.East;
        return vy > 0 ? VfxFacing.North : VfxFacing.South;
    }

    /// <summary>
    /// 움직임 <paramref name="motion"/>의 <paramref name="t"/>초(시뮬레이션 시간 — 길 시간은 × <paramref name="speed"/>) 병아리 그림. 중심점 = 효과 자리.
    /// 걷기·대시·원 = 나아가는 쪽을 보고 걸은 거리로 걷기 그림(멈추면 서 있기), 중심점 = 발밑. 휘두르기 = 동쪽을 보고 서서 <paramref name="prop"/>를 손에 들고
    /// 효과 회전(칼 방향)대로 돌림, 중심점 = 쥔 점(효과 자리 — 길이 손을 칼 쪽으로 조금 내밀어도 몸은 제자리). 제자리 = 남쪽을 보고 서 있기.
    /// </summary>
    public static VfxActorFrame Frame(VfxMotion motion, double t, double speed = 1, double size = VfxMotionPath.DefaultSize, VfxPreviewProp prop = VfxPreviewProps.Default)
    {
        switch (motion)
        {
            case VfxMotion.Walk:
            case VfxMotion.Dash:
            case VfxMotion.Circle:
            {
                var (vx, vy) = VfxMotionPath.Velocity(motion, t, size, speed);
                bool moving = vx * vx + vy * vy >= MovingSpeed * MovingSpeed;
                return Pose(FacingOf(vx, vy), moving ? WalkPose(VfxMotionPath.Distance(motion, t, size, speed)) : 0);
            }
            case VfxMotion.Swing:
            {
                var (_, _, rot) = VfxMotionPath.At(motion, t, size, speed);
                double reach = VfxMotionPath.SwingReach(size);
                int angle = (int)Math.Round(rot / AngleStep), reachKey = (int)Math.Round(reach * 4);
                return Swings.GetOrAdd((prop, angle, reachKey), k => Swing(k.Prop, k.Angle * AngleStep, k.Reach / 4.0));
            }
            default:
                return Pose(VfxFacing.South, 0);
        }
    }

    /// <summary>동쪽을 보고 선 병아리 + 손에서 <paramref name="reach"/>px 내민 쥔 점에 <paramref name="degrees"/>°로 돌린 소품. 중심점 = 쥔 점.</summary>
    private static VfxActorFrame Swing(VfxPreviewProp prop, double degrees, double reach)
    {
        var chick = Pose(VfxFacing.East, 0).Image;
        double rad = degrees * (Math.PI / 180);
        // 발밑 가운데 = (0, 0), 위 +
        double gx = HandX + Math.Cos(rad) * reach, gy = HandY + Math.Sin(rad) * reach;
        var sprite = VfxPreviewProps.Get(prop);
        double r = sprite?.Radius ?? 0;
        int minX = (int)Math.Floor(Math.Min(-FrameWidth / 2.0, gx - r)), maxX = (int)Math.Ceiling(Math.Max(FrameWidth / 2.0, gx + r));
        int minY = (int)Math.Floor(Math.Min(0, gy - r)), maxY = (int)Math.Ceiling(Math.Max(FrameHeight, gy + r));
        var img = new PixelImage(maxX - minX, maxY - minY);
        img.Composite(chick, -FrameWidth / 2 - minX, maxY - FrameHeight);
        double px = gx - minX, py = maxY - gy;
        if (sprite is not null) VfxPreviewProps.Draw(img, sprite, px, py, degrees);
        return new VfxActorFrame(img, px, py, 0, 1, 1);
    }

    /// <summary>
    /// 미리보기에 병아리를 보이는지: 미리보기 움직임이 있거나(길을 걷는 병아리) 대상 그림 방출기(잔상 — <see cref="VfxBuiltinTextures.Actor"/>)가 있을 때.
    /// 제자리 효과(날씨·불·폭발 등)는 병아리 없이 효과만(VFX 쪽 미리보기·패키지 미리보기 움짤이 같이 씀).
    /// </summary>
    public static bool Shows(VfxEffect fx) => fx.PreviewMotion != VfxMotion.None || UsesActor(fx);

    /// <summary>대상 그림 방출기(잔상 — <see cref="VfxBuiltinTextures.Actor"/>)가 있는지(병아리가 없으면 잔상이 비어 있음).</summary>
    public static bool UsesActor(VfxEffect fx)
    {
        foreach (var e in fx.Emitters)
            if (e.Enabled && e.Kind == VfxEmitterKind.Particles && e.Texture == VfxBuiltinTextures.Actor) return true;
        return false;
    }

    /// <summary>
    /// 대상 그림 <paramref name="a"/>를 중심점이 판의 (<paramref name="ox"/>, <paramref name="oy"/>)(px, 아래 +y)에 오게, 그림 회전(반시계)·배율대로 가장 가까운 픽셀로 덮어 그린다
    /// (VFX 탭 미리보기·패키지 미리보기 움짤이 같이 씀).
    /// </summary>
    public static void Draw(PixelImage target, VfxActorFrame a, double ox, double oy)
    {
        var img = a.Image;
        if (a.Rotation == 0 && a.ScaleX == 1 && a.ScaleY == 1)
        {
            target.Composite(img, (int)Math.Floor(ox - a.PivotX + 0.5), (int)Math.Floor(oy - a.PivotY + 0.5));
            return;
        }
        double rad = a.Rotation * Math.PI / 180, cos = Math.Cos(rad), sin = Math.Sin(rad);
        if (a.ScaleX == 0 || a.ScaleY == 0) return;
        // 그린 자리의 둘레(그림 네 귀퉁이를 돌린 것)
        double reach = Math.Sqrt(Math.Pow(Math.Max(a.PivotX, img.Width - a.PivotX) * Math.Abs(a.ScaleX), 2) + Math.Pow(Math.Max(a.PivotY, img.Height - a.PivotY) * Math.Abs(a.ScaleY), 2));
        int x0 = Math.Max(0, (int)Math.Floor(ox - reach)), x1 = Math.Min(target.Width - 1, (int)Math.Ceiling(ox + reach));
        int y0 = Math.Max(0, (int)Math.Floor(oy - reach)), y1 = Math.Min(target.Height - 1, (int)Math.Ceiling(oy + reach));
        var src = img.Pixels;
        var dst = target.Pixels;
        for (int y = y0; y <= y1; y++)
        {
            // 판(아래 +) → 월드(위 +) → 돌림을 되돌림 → 그림(아래 +)
            double ry = oy - (y + 0.5);
            for (int x = x0; x <= x1; x++)
            {
                double rx = x + 0.5 - ox;
                double dx = (rx * cos + ry * sin) / a.ScaleX, dy = (-rx * sin + ry * cos) / a.ScaleY;
                int u = (int)Math.Floor(a.PivotX + dx), v = (int)Math.Floor(a.PivotY - dy);
                if ((uint)u >= (uint)img.Width || (uint)v >= (uint)img.Height) continue;
                var c = src[v * img.Width + u];
                if (c.A == 0) continue;
                int i = y * target.Width + x;
                dst[i] = Color32.BlendOver(dst[i], c);
            }
        }
    }
}
