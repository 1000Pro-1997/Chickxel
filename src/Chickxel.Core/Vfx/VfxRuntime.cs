using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>
/// 엔진 안에서 VFX를 치킥셀과 같게 돌리는 바퀴(Unity <c>ChickxelVfx</c> 컴포넌트가 씀 — 이 파일은 Chickxel.Core와 ChickxelVfxRuntime이 함께 컴파일).
/// 애니메이션의 VFX 그리기(AnimVfxRenderer)와 똑같이: 장면 fps를 1/60초 이하 작은 걸음으로 나눈 걸음마다 효과 자리·회전·방출·잔상 그림을 넣고
/// <see cref="VfxSimulation.Step"/>, 그림은 파티클을 감싸는 정수 칸(효과 자리에서 <see cref="MaxReach"/> 안)에 그린다.
/// 자리는 시뮬레이션 px(y 위 +): 엔진 세계 px를 효과가 붙은 오브젝트의 세계 크기 s로 나눈 값(그릴 때 s를 곱해 둠 — 파티클 크기가 오브젝트를 따라 커짐).
/// 엔진은 프레임마다 지금 자리만 알므로 한 프레임에 걸음이 여럿이면 앞 프레임 자리에서 지금 자리로 고르게 옮겨 간 것으로 본다.
/// </summary>
public sealed class VfxRuntime
{
    /// <summary>효과 자리에서 그리는 범위 한계(시뮬레이션 px — AnimVfxRenderer와 같음).</summary>
    public const int MaxReach = 2048;

    /// <summary>그림 버퍼 크기를 올리는 단위(px) — 범위가 조금 바뀔 때마다 다시 만들지 않게.</summary>
    private const int BufferStep = 32;

    private double _lastX, _lastY, _lastRotation;
    private bool _lastEmit;

    /// <param name="fps">장면 fps(걸음 = 1/(fps × 작은 걸음 수)초).</param>
    public VfxRuntime(VfxEffect effect, int seed, int fps)
    {
        Simulation = new VfxSimulation(effect, seed);
        Fps = Math.Max(1, fps);
        Substeps = Math.Max(1, (int)Math.Ceiling(1.0 / (Fps * VfxSimulation.MaxSubstep) - 1e-9));
        StepSeconds = 1.0 / (Fps * Substeps);
    }

    public VfxSimulation Simulation { get; }
    public int Fps { get; }
    /// <summary>장면 프레임 하나를 나눈 작은 걸음 수.</summary>
    public int Substeps { get; }
    public double StepSeconds { get; }

    /// <summary><see cref="Start"/> 뒤 걸은 걸음 수(장면 프레임 = 걸음 ÷ <see cref="Substeps"/>).</summary>
    public int Step { get; private set; }

    public bool Started { get; private set; }

    /// <summary>마지막 <see cref="Draw"/>의 그림 버퍼(<see cref="Width"/>×<see cref="Height"/>만 뜻이 있음, 줄 간격 = 버퍼 가로). 그린 적 없으면 null.</summary>
    public PixelImage? Buffer { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    /// <summary>그림 왼쪽 위의 시뮬레이션 px 자리(x 오른쪽 +, y 위 +).</summary>
    public int Left { get; private set; }
    public int Top { get; private set; }

    /// <summary>처음부터: 효과를 <paramref name="x"/>·<paramref name="y"/>(시뮬레이션 px)·<paramref name="rotation"/>(°, 반시계 +)에 곧바로 두고 시간 0.</summary>
    public void Start(double x, double y, double rotation, bool emitting, VfxActorFrame? actor)
    {
        Simulation.Restart();
        Simulation.Teleport(x, y, rotation);
        Simulation.Emitting = emitting;
        Simulation.Actor = actor;
        _lastX = x;
        _lastY = y;
        _lastRotation = rotation;
        _lastEmit = emitting;
        Step = 0;
        Started = true;
    }

    /// <summary>
    /// 시작부터 <paramref name="seconds"/>초 시점까지 걷는다(걸음 끝이 그 시각을 넘지 않는 만큼). 지금 자리·회전·방출·잔상 그림을 넣되, 걸음이 여럿이면
    /// 앞 자리에서 지금 자리로 고르게 옮기고(회전은 짧은 쪽으로), 방출은 AnimVfxRenderer처럼 앞 값이 이번 걸음들에 걸린다.
    /// </summary>
    public void Advance(double seconds, double x, double y, double rotation, bool emitting, VfxActorFrame? actor)
    {
        if (!Started) Start(x, y, rotation, emitting, actor);
        // 엔진이 주는 시각은 float 곡선 값이라 걸음 경계 바로 아래로 떨어질 수 있어 걸음의 1/1000만큼 너그럽게
        int target = (int)Math.Floor(seconds * Fps * Substeps + 1e-3);
        int pending = target - Step;
        if (pending > 0)
        {
            var sim = Simulation;
            double x0 = _lastX, y0 = _lastY, r0 = _lastRotation;
            double dr = DeltaAngle(r0, rotation);
            for (int i = 1; i <= pending; i++)
            {
                double f = (double)i / pending;
                sim.Emitting = _lastEmit;
                sim.Actor = actor;
                sim.OriginX = x0 + (x - x0) * f;
                sim.OriginY = y0 + (y - y0) * f;
                sim.OriginRotation = r0 + dr * f;
                sim.Step(StepSeconds);
                Step++;
            }
        }
        _lastX = x;
        _lastY = y;
        _lastRotation = rotation;
        _lastEmit = emitting;
    }

    /// <summary>
    /// 지금 파티클을 <see cref="Buffer"/>에 그린다(AnimVfxRenderer.Draw와 같은 칸: 파티클을 감싸는 정수 칸, 효과 자리에서 <see cref="MaxReach"/> 안).
    /// 그릴 것이 없으면 false(<see cref="Width"/>·<see cref="Height"/> 0).
    /// </summary>
    public bool Draw()
    {
        Width = Height = 0;
        var sim = Simulation;
        var b = sim.Bounds();
        if (b.IsEmpty) return false;
        double ox = sim.OriginX, oy = sim.OriginY;
        int left = (int)Math.Floor(Math.Max(b.MinX, ox - MaxReach)), right = (int)Math.Ceiling(Math.Min(b.MaxX, ox + MaxReach));
        int bottom = (int)Math.Floor(Math.Max(b.MinY, oy - MaxReach)), top = (int)Math.Ceiling(Math.Min(b.MaxY, oy + MaxReach));
        int w = right - left, h = top - bottom;
        if (w <= 0 || h <= 0) return false;
        var buffer = Buffer;
        if (buffer is null || buffer.Width < w || buffer.Height < h)
        {
            int bw = Math.Max(buffer?.Width ?? 0, RoundUp(w)), bh = Math.Max(buffer?.Height ?? 0, RoundUp(h));
            Buffer = buffer = new PixelImage(bw, bh);
        }
        // 버퍼가 더 커도 왼쪽 위 w×h 칸은 꼭 맞는 그림과 같은 픽셀(가운데를 버퍼 크기로 잡음)
        sim.Render(buffer, left + buffer.Width * 0.5, top - buffer.Height * 0.5, clear: true);
        Width = w;
        Height = h;
        Left = left;
        Top = top;
        return true;
    }

    private static int RoundUp(int v) => Math.Min(2 * MaxReach, (v + BufferStep - 1) / BufferStep * BufferStep);

    /// <summary><paramref name="from"/>에서 <paramref name="to"/>로 짧은 쪽으로 도는 각(°, −180~180).</summary>
    private static double DeltaAngle(double from, double to)
    {
        double d = (to - from) % 360;
        if (d > 180) d -= 360;
        else if (d < -180) d += 360;
        return d;
    }
}
