namespace OneUI.Components.Reference;

/// <summary>
/// An <see cref="IUiScheduler"/> whose clock only moves when a test says so, for deterministic timer tests: nothing runs until
/// <see cref="Advance(TimeSpan)"/> passes its due time, and callbacks run in due-time order on the calling thread.
/// </summary>
public sealed class ManualScheduler : IUiScheduler
{
    private readonly List<Entry> _entries = [];
    private long _order;

    /// <summary>The scheduler's clock: the sum of everything passed to <see cref="Advance(TimeSpan)"/>.</summary>
    public TimeSpan Now { get; private set; }

    /// <summary>How many callbacks are waiting.</summary>
    public int PendingCount => _entries.Count;

    /// <inheritdoc />
    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var e = new Entry(this, Now + delay, _order++, callback);
        _entries.Add(e);
        return e;
    }

    /// <summary>Moves the clock forward, running every callback that comes due on the way, each at its own due time. Callbacks that schedule more work have it run too if it falls inside the span.</summary>
    /// <param name="by">How far to move; not negative.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="by"/> is negative.</exception>
    public void Advance(TimeSpan by)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(by, TimeSpan.Zero);

        TimeSpan target = Now + by;
        while (true)
        {
            Entry? next = null;
            foreach (Entry e in _entries)
            {
                if (e.Due <= target && (next is null || e.Due < next.Due || (e.Due == next.Due && e.Order < next.Order)))
                {
                    next = e;
                }
            }

            if (next is null)
            {
                break;
            }

            _entries.Remove(next);
            Now = next.Due;
            next.Callback();
        }

        Now = target;
    }

    private sealed class Entry(ManualScheduler owner, TimeSpan due, long order, Action callback) : IDisposable
    {
        public TimeSpan Due { get; } = due;

        public long Order { get; } = order;

        public Action Callback { get; } = callback;

        public void Dispose() => owner._entries.Remove(this);
    }
}
