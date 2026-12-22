using Chickxel.Core.Community;

namespace Chickxel.Core.Tests;

public class UsageClockTests
{
    private static TimeSpan M(double minutes) => TimeSpan.FromMinutes(minutes);

    [Fact]
    public void Counts_only_active_time_sends_first_at_once_then_every_five_minutes()
    {
        var clock = new UsageClock();
        clock.Tick(M(0), active: false);
        Assert.True(clock.Due(M(0)));
        Assert.Equal(0, clock.Take(M(0)));

        for (int m = 1; m <= 4; m++) clock.Tick(M(m), active: m != 2);
        Assert.Equal(3, clock.PendingMinutes, 6);
        Assert.False(clock.Due(M(4)));
        clock.Tick(M(5), active: true);
        Assert.True(clock.Due(M(5)));
        Assert.Equal(4, clock.Take(M(5)));
        Assert.False(clock.Due(M(6)));
    }

    [Fact]
    public void Long_gaps_count_two_minutes_and_unsent_minutes_come_back_up_to_the_cap()
    {
        var clock = new UsageClock();
        clock.Tick(M(0), active: true);
        clock.Take(M(0));
        clock.Tick(M(60), active: true);
        Assert.Equal(2, clock.PendingMinutes, 6);

        int taken = clock.Take(M(60));
        clock.Return(taken, first: false);
        clock.Return(20, first: false);
        Assert.Equal(UsageClock.MaxPending, clock.PendingMinutes, 6);
    }

    [Fact]
    public void A_failed_first_signal_is_sent_again()
    {
        var clock = new UsageClock();
        clock.Tick(M(0), active: false);
        clock.Return(clock.Take(M(0)), first: true);
        Assert.True(clock.Due(M(1)));
    }
}
