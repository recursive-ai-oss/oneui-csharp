namespace OneUI.Components;

/// <summary>
/// The clock of a <see cref="UiContext"/>: the host schedules a callback after a delay and calls it on the UI thread. The browser host
/// uses <c>setTimeout</c>, a native host its event loop's timers, and tests a <see cref="Reference.ManualScheduler"/> they advance by hand.
/// </summary>
public interface IUiScheduler
{
    /// <summary>Runs <paramref name="callback"/> once, after <paramref name="delay"/>, on the UI thread, outside any other callback.</summary>
    /// <param name="delay">The delay; zero or more.</param>
    /// <param name="callback">The work; it must not be called after the returned handle is disposed.</param>
    /// <returns>A handle whose disposal cancels the callback if it has not run yet; disposing twice or after it ran is harmless.</returns>
    IDisposable Schedule(TimeSpan delay, Action callback);
}

internal sealed class UiTimer : IDisposable
{
    private readonly UiContext _context;
    private readonly IUiScheduler _scheduler;
    private readonly Action _callback;
    private readonly TimeSpan _interval;
    private readonly bool _repeat;
    private IDisposable? _handle;

    internal UiTimer(UiContext context, IUiScheduler scheduler, TimeSpan delay, Action callback, bool repeat)
    {
        _context = context;
        _scheduler = scheduler;
        _callback = callback;
        _repeat = repeat;
        _interval = delay;
        IsActive = true;
        _handle = scheduler.Schedule(delay, Fire);
    }

    internal bool IsActive { get; private set; }

    public void Dispose()
    {
        IsActive = false;
        _handle?.Dispose();
        _handle = null;
    }

    private void Fire()
    {
        if (!IsActive)
        {
            return;
        }

        if (_repeat)
        {
            // Re-arm before the callback so the callback can dispose the timer.
            _handle = _scheduler.Schedule(_interval, Fire);
        }
        else
        {
            IsActive = false;
            _handle = null;
        }

        _context.Batch(_callback);
    }
}
