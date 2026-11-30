namespace Trailblazor.Testing.Server.Tests;

public class TestClockTests
{
    private static readonly DateTimeOffset Start = new(2026, 7, 2, 9, 0, 0, TimeSpan.Zero);
    private readonly TestClock _clock = new(Start);

    [Fact]
    public void Advance_ShouldFireATimerAtItsOwnTime_WhenItPassesTheTimersDueTime()
    {
        var fired = new List<DateTimeOffset>();
        using var timer = _clock.CreateTimer(_ => fired.Add(_clock.GetUtcNow()), null, TimeSpan.FromSeconds(10),
            Timeout.InfiniteTimeSpan);

        var now = _clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal((Start.AddSeconds(10), Start.AddMinutes(1)), (fired.Single(), now));
    }

    [Fact]
    public void Advance_ShouldFireARepeatingTimerOncePerPeriod_WhenItPassesSeveralPeriods()
    {
        var fired = 0;
        using var timer = _clock.CreateTimer(_ => fired++, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));

        _clock.Advance(TimeSpan.FromSeconds(3.5));

        Assert.Equal(3, fired);
    }

    [Fact]
    public void Advance_ShouldFireTimersInTheOrderTheyComeDue_WhenSeveralArePassed()
    {
        var fired = new List<string>();
        using var late = _clock.CreateTimer(_ => fired.Add("late"), null, TimeSpan.FromSeconds(2),
            Timeout.InfiniteTimeSpan);
        using var early = _clock.CreateTimer(_ => fired.Add("early"), null, TimeSpan.FromSeconds(1),
            Timeout.InfiniteTimeSpan);

        _clock.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(["early", "late"], fired);
    }

    [Fact]
    public void Advance_ShouldSkipATimer_WhenItIsDisposedOrStopped()
    {
        var fired = 0;
        var disposed = _clock.CreateTimer(_ => fired++, null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
        using var stopped = _clock.CreateTimer(_ => fired++, null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
        disposed.Dispose();
        stopped.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        _clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal((0, false), (fired, disposed.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan)));
    }

    [Fact]
    public async Task Advance_ShouldEndADelay_WhenItPassesTheDelay()
    {
        var delay = Task.Delay(TimeSpan.FromSeconds(30), _clock, TestContext.Current.CancellationToken);

        _clock.Advance(TimeSpan.FromSeconds(30));

        await delay.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Advance_ShouldThrow_WhenGivenANegativeDuration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _clock.Advance(TimeSpan.FromSeconds(-1)));
    }

    [Fact]
    public void SetUtcNow_ShouldLeaveTimersTheTimeTheyHaveLeft_WhenGivenALaterTime()
    {
        var fired = 0;
        using var timer = _clock.CreateTimer(_ => fired++, null, TimeSpan.FromSeconds(10), Timeout.InfiniteTimeSpan);
        var started = _clock.GetTimestamp();

        _clock.SetUtcNow(Start.AddHours(2));
        var firedOnSet = fired;
        _clock.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal((0, 1, Start.AddHours(2).AddSeconds(10), TimeSpan.FromSeconds(10)),
            (firedOnSet, fired, _clock.GetUtcNow(), _clock.GetElapsedTime(started)));
    }

    [Fact]
    public void SetUtcNow_ShouldMoveTheTimeBack_WhenGivenAnEarlierTime()
    {
        _clock.SetUtcNow(Start.AddDays(-1));

        Assert.Equal(Start.AddDays(-1), _clock.GetUtcNow());
    }

    [Fact]
    public async Task CreateTimer_ShouldFireWithoutAnAdvance_WhenTheTimerIsDueNow()
    {
        var fired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using var timer = _clock.CreateTimer(_ => fired.SetResult(), null, TimeSpan.Zero, Timeout.InfiniteTimeSpan);

        await fired.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(Start, _clock.GetUtcNow());
    }
}
