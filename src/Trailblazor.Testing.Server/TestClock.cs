namespace Trailblazor.Testing.Server;

// The app's TimeProvider under test: it starts at the real time and then moves only when a test moves it.
internal sealed class TestClock : TimeProvider
{
    private readonly Lock _gate = new();
    // Held through each advance, timers' callbacks included, so two advances at once both count in full.
    private readonly Lock _advancing = new();
    private readonly List<ClockTimer> _timers = [];
    private DateTimeOffset _now;
    // Timers count elapsed time, as the system's do, so setting the time neither fires nor delays them.
    private long _elapsed;
    private long _scheduled;

    public TestClock(DateTimeOffset start)
    {
        _now = start;
        _elapsed = start.UtcTicks;
    }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    public override long GetTimestamp()
    {
        lock (_gate)
        {
            return _elapsed;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new ClockTimer(this, callback, state);
        timer.Change(dueTime, period);
        return timer;
    }

    public DateTimeOffset Advance(TimeSpan by)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(by, TimeSpan.Zero);
        lock (_advancing)
        {
            RunUntil(GetTimestamp() + by.Ticks);
            return GetUtcNow();
        }
    }

    // Sets the date and time, as changing the system's clock does: timers keep the time they have left.
    public void SetUtcNow(DateTimeOffset now)
    {
        lock (_gate)
        {
            _now = now;
        }
    }

    private void RunUntil(long end)
    {
        while (true)
        {
            ClockTimer? next;
            lock (_gate)
            {
                next = _timers.Where(timer => timer.Due <= end).MinBy(timer => (timer.Due, timer.Order));
                var to = Math.Max(_elapsed, next?.Due ?? end);
                _now += TimeSpan.FromTicks(to - _elapsed);
                _elapsed = to;
                if (next is null)
                {
                    return;
                }

                if (next.Period > 0)
                {
                    next.Due += next.Period;
                }
                else
                {
                    _timers.Remove(next);
                }
            }

            next.Callback(next.State);
        }
    }

    private bool Change(ClockTimer timer, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dueTime, Timeout.InfiniteTimeSpan);
        ArgumentOutOfRangeException.ThrowIfLessThan(period, Timeout.InfiniteTimeSpan);
        lock (_gate)
        {
            if (timer.Disposed)
            {
                return false;
            }

            _timers.Remove(timer);
            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                return true;
            }

            timer.Due = _elapsed + dueTime.Ticks;
            timer.Period = period > TimeSpan.Zero ? period.Ticks : 0;
            timer.Order = _scheduled++;
            _timers.Add(timer);
        }

        // A timer due now fires soon on another thread, as the system's does, not inside the call that set it.
        if (dueTime == TimeSpan.Zero)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                lock (_advancing)
                {
                    RunUntil(GetTimestamp());
                }
            });
        }

        return true;
    }

    private void Remove(ClockTimer timer)
    {
        lock (_gate)
        {
            timer.Disposed = true;
            _timers.Remove(timer);
        }
    }

    private sealed class ClockTimer(TestClock clock, TimerCallback callback, object? state) : ITimer
    {
        public TimerCallback Callback { get; } = callback;

        public object? State { get; } = state;

        public long Due { get; set; }

        public long Period { get; set; }

        public long Order { get; set; }

        public bool Disposed { get; set; }

        public bool Change(TimeSpan dueTime, TimeSpan period) => clock.Change(this, dueTime, period);

        public void Dispose() => clock.Remove(this);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
