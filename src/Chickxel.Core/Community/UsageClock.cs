namespace Chickxel.Core.Community;

/// <summary>
/// 익명 사용 통계(<c>POST /api/app/ping</c>)에 보낼 "실제로 쓴 시간"을 센다(시각은 밖에서 넣음 — 화면·네트워크 없음).
/// 앱은 <see cref="Interval"/>마다 <see cref="Tick"/>을 부르며 그동안 앱을 쓰고 있었는지(창이 앞에 있고 최근 입력이 있음)를 알려 주고,
/// <see cref="Due"/>면 <see cref="Take"/>로 보낼 분을 꺼내 보낸 뒤, 보내지 못하면 <see cref="Return"/>으로 돌려놓는다.
/// 한 번에 <see cref="MaxStep"/>보다 긴 틈(컴퓨터가 잠든 사이 등)은 그만큼만 세고, 보내지 못한 시간은 <see cref="MaxPending"/>까지만 모은다.
/// </summary>
public sealed class UsageClock
{
    /// <summary>앱이 <see cref="Tick"/>을 부르는 간격.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    /// <summary>보내는 간격(서버는 한 번에 10분까지 받음).</summary>
    public static readonly TimeSpan SendEvery = TimeSpan.FromMinutes(5);
    /// <summary>틱 한 번에 더하는 가장 긴 시간.</summary>
    public static readonly TimeSpan MaxStep = Interval * 2;
    /// <summary>보내지 못해 모아 두는 가장 긴 시간(분).</summary>
    public const int MaxPending = 10;

    private TimeSpan? _last;
    private TimeSpan _lastSent;
    private double _pending;
    private bool _sentOnce;

    /// <summary>아직 보내지 않은 쓴 시간(분).</summary>
    public double PendingMinutes => _pending;

    /// <summary>시각 <paramref name="now"/>(늘 늘어나는 시계)에 잰다. 지난 틱부터 앱을 쓰고 있었으면(<paramref name="active"/>) 그 시간(최대 <see cref="MaxStep"/>)을 센다.</summary>
    public void Tick(TimeSpan now, bool active)
    {
        if (active && _last is { } last && now > last)
            _pending = Math.Min(MaxPending, _pending + Math.Min((now - last).TotalMinutes, MaxStep.TotalMinutes));
        _last = now;
    }

    /// <summary>보낼 때인지: 이번 실행의 첫 신호(설치·버전 알림, 0분이어도)이거나 마지막으로 보낸 뒤 <see cref="SendEvery"/>가 지났고 쓴 시간이 1분 이상.</summary>
    public bool Due(TimeSpan now) => !_sentOnce || now - _lastSent >= SendEvery && _pending >= 1;

    /// <summary>보낼 분(정수, 남는 부분은 다음에)을 꺼내고 보낸 시각을 적는다.</summary>
    public int Take(TimeSpan now)
    {
        int minutes = (int)Math.Floor(_pending);
        _pending -= minutes;
        _lastSent = now;
        _sentOnce = true;
        return minutes;
    }

    /// <summary>보내지 못한 분을 돌려놓는다(다음에 다시 — <see cref="MaxPending"/>까지). 첫 신호였으면 다음 틱에 다시 보낸다.</summary>
    public void Return(int minutes, bool first)
    {
        _pending = Math.Min(MaxPending, _pending + minutes);
        if (first) _sentOnce = false;
    }
}
