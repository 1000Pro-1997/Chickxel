namespace Chickxel.Core.Edit;

/// <summary>
/// 손떨림 보정: 그리는 점이 포인터를 시간에 따라 부드럽게 따라간다(지수 평활 — 세기가 클수록 느리게, 이벤트가 잦든 드물든 같은 빠르기).
/// 포인터가 멈춰도 <see cref="Update"/>를 계속 부르면 점이 포인터로 다가간다. 획을 마칠 때 <see cref="CatchUp"/>으로 남은 길을 이어 끝이 포인터에 닿게 한다.
/// </summary>
public sealed class StrokeStabilizer
{
    public const int MaxStrength = 10;
    /// <summary>세기 1의 시간 상수(ms).</summary>
    public const double MsPerStrength = 18;
    /// <summary>획을 마칠 때 따라잡기 한 걸음(ms)과 멈출 거리(px).</summary>
    private const double CatchUpStepMs = 8, CatchUpDone = 0.35;
    private const int MaxCatchUpSteps = 400;

    private readonly double _tau;
    private double _time;

    /// <param name="strength">0 = 보정 없음(늘 포인터 자리), 1~<see cref="MaxStrength"/>.</param>
    public StrokeStabilizer(int strength, double x, double y, double timeMs)
    {
        Strength = Math.Clamp(strength, 0, MaxStrength);
        _tau = Strength * MsPerStrength;
        X = x;
        Y = y;
        _time = timeMs;
    }

    public int Strength { get; }
    public double X { get; private set; }
    public double Y { get; private set; }

    /// <summary>포인터가 (<paramref name="x"/>, <paramref name="y"/>)에 있는 시각 <paramref name="timeMs"/>까지 점을 옮기고 새 자리를 돌려준다.</summary>
    public (double X, double Y) Update(double x, double y, double timeMs)
    {
        double dt = Math.Max(0, timeMs - _time);
        _time = Math.Max(_time, timeMs);
        if (_tau <= 0)
        {
            X = x;
            Y = y;
        }
        else if (dt > 0)
        {
            double k = 1 - Math.Exp(-dt / _tau);
            X += (x - X) * k;
            Y += (y - Y) * k;
        }
        return (X, Y);
    }

    /// <summary>획을 마칠 때: 포인터 자리(<paramref name="x"/>, <paramref name="y"/>)로 다가가는 자리들(마지막은 포인터 자리).</summary>
    public IEnumerable<(double X, double Y)> CatchUp(double x, double y)
    {
        for (int i = 0; i < MaxCatchUpSteps; i++)
        {
            double dx = x - X, dy = y - Y;
            if (dx * dx + dy * dy <= CatchUpDone * CatchUpDone) break;
            yield return Update(x, y, _time + CatchUpStepMs);
        }
        X = x;
        Y = y;
        yield return (x, y);
    }
}
