namespace OneUI.Components;

public sealed partial class UiContext
{
    private IDocumentQueries? _queries;
    private bool _queriesSet;

    /// <summary>
    /// Where timers get their clock. Null (the default) means the host has none and <see cref="SetTimeout"/> throws; check
    /// <see cref="HasScheduler"/> to fall back. Set it once, before components start timers.
    /// </summary>
    public IUiScheduler? Scheduler { get; set; }

    /// <summary>Whether <see cref="Scheduler"/> is set.</summary>
    public bool HasScheduler => Scheduler is not null;

    /// <summary>
    /// The backend's answers to layout and focus questions. Defaults to the sink when it implements <see cref="IDocumentQueries"/>; set it
    /// to supply them separately. Null when the backend cannot answer.
    /// </summary>
    public IDocumentQueries? Queries
    {
        get => _queriesSet ? _queries : _sink as IDocumentQueries;
        set
        {
            _queries = value;
            _queriesSet = true;
        }
    }

    /// <summary>Whether <see cref="Queries"/> is available, so <see cref="GetBoundingClientRect(int)"/> and the other queries work.</summary>
    public bool HasQueries => Queries is not null;

    /// <summary>
    /// Runs a callback once after a delay, on the UI thread, as one batch (like an event handler). The callback does not run after the
    /// returned handle is disposed.
    /// </summary>
    /// <param name="delay">The delay; zero or more.</param>
    /// <param name="callback">The work. An exception it throws goes to the host's timer machinery, not to the component.</param>
    /// <returns>A handle; disposing it cancels the timer.</returns>
    /// <exception cref="InvalidOperationException">The host set no <see cref="Scheduler"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="delay"/> is negative or infinite.</exception>
    public IDisposable SetTimeout(TimeSpan delay, Action callback) => CreateTimer(delay, callback, repeat: false);

    /// <summary>
    /// Runs a callback every <paramref name="interval"/>, on the UI thread, as one batch each time, until the handle is disposed. A slow
    /// callback does not queue extra runs: the next one is scheduled when the previous one starts.
    /// </summary>
    /// <param name="interval">The period; greater than zero.</param>
    /// <param name="callback">The work.</param>
    /// <returns>A handle; disposing it stops the timer, also from inside the callback.</returns>
    /// <exception cref="InvalidOperationException">The host set no <see cref="Scheduler"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not greater than zero, or is infinite.</exception>
    public IDisposable SetInterval(TimeSpan interval, Action callback)
    {
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), "An interval must be greater than zero.");
        }

        return CreateTimer(interval, callback, repeat: true);
    }

    internal UiTimer CreateTimer(TimeSpan delay, Action callback, bool repeat)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (delay < TimeSpan.Zero || delay == System.Threading.Timeout.InfiniteTimeSpan || delay > TimeSpan.FromDays(24))
        {
            throw new ArgumentOutOfRangeException(nameof(delay), "A delay must be between zero and 24 days.");
        }

        IUiScheduler scheduler = Scheduler ?? throw new InvalidOperationException("The host gave this context no scheduler (UiContext.Scheduler); check HasScheduler.");
        return new UiTimer(this, scheduler, delay, callback, repeat);
    }

    /// <summary>The viewport's size in CSS pixels. Commits pending changes first.</summary>
    /// <returns>The size.</returns>
    /// <exception cref="InvalidOperationException">The backend answers no queries, or this is called while a commit is being built or applied (inside a binding or the sink).</exception>
    public DomSize GetViewportSize() => Ask().GetViewportSize();

    /// <summary>
    /// An element's border box in viewport coordinates (<c>getBoundingClientRect()</c>). Valid straight after the change that created or
    /// moved the element: pending changes are committed first, so the box is the one the document lays out for what the component has
    /// described so far.
    /// </summary>
    /// <param name="node">The element id.</param>
    /// <returns>The box, or <see langword="null"/> when the element has none (unknown, detached, <c>display: none</c>).</returns>
    /// <exception cref="InvalidOperationException">As for <see cref="GetViewportSize"/>.</exception>
    public DomRect? GetBoundingClientRect(int node) => Ask().GetBoundingClientRect(node);

    /// <summary>An element's scroll position and extent. Commits pending changes first.</summary>
    /// <param name="node">The element id.</param>
    /// <returns>The metrics, or <see langword="null"/> when the element has no box.</returns>
    /// <exception cref="InvalidOperationException">As for <see cref="GetViewportSize"/>.</exception>
    public ScrollMetrics? GetScrollMetrics(int node) => Ask().GetScrollMetrics(node);

    /// <summary>The elements inside <paramref name="root"/> that Tab reaches, in order; see <see cref="IDocumentQueries.GetTabbableNodes"/>. Commits pending changes first.</summary>
    /// <param name="root">The subtree's root element id.</param>
    /// <returns>The ids in focus order.</returns>
    /// <exception cref="InvalidOperationException">As for <see cref="GetViewportSize"/>.</exception>
    public IReadOnlyList<int> GetTabbableNodes(int root) => Ask().GetTabbableNodes(root);

    /// <summary>
    /// Moves focus to the first element inside <paramref name="root"/> that Tab reaches, as <c>focus()</c> does. Commits pending changes
    /// first, then records the focus request like <see cref="Focus(int)"/>.
    /// </summary>
    /// <param name="root">The subtree's root element id.</param>
    /// <returns>Whether there was such an element.</returns>
    /// <exception cref="InvalidOperationException">As for <see cref="GetViewportSize"/>.</exception>
    public bool FocusFirstTabbable(int root)
    {
        IReadOnlyList<int> order = GetTabbableNodes(root);
        if (order.Count == 0)
        {
            return false;
        }

        Focus(order[0]);
        return true;
    }

    /// <summary>The element that has keyboard focus (<c>document.activeElement</c>). Commits pending changes first.</summary>
    /// <returns>The element id, or 0 when none has.</returns>
    /// <exception cref="InvalidOperationException">As for <see cref="GetViewportSize"/>.</exception>
    public int GetActiveElement() => Ask().GetActiveElement();

    /// <summary>Whether <paramref name="node"/> is <paramref name="ancestor"/> or inside it (<c>Node.contains</c>). Commits pending changes first.</summary>
    /// <param name="ancestor">The element id.</param>
    /// <param name="node">The node id.</param>
    /// <returns>True when it is.</returns>
    /// <exception cref="InvalidOperationException">As for <see cref="GetViewportSize"/>.</exception>
    public bool Contains(int ancestor, int node) => Ask().Contains(ancestor, node);

    /// <summary>Whether an element or an ancestor is <c>inert</c>. Commits pending changes first.</summary>
    /// <param name="node">The element id.</param>
    /// <returns>True when inert.</returns>
    /// <exception cref="InvalidOperationException">As for <see cref="GetViewportSize"/>.</exception>
    public bool IsInert(int node) => Ask().IsInert(node);

    /// <summary>
    /// Recomputes dirty bindings and commits every change recorded so far to the sink now, even inside a batch (the way the layout queries
    /// do before they answer). Use it when code that holds an <see cref="ElementRef"/> or node id needs the element to exist first.
    /// </summary>
    /// <exception cref="InvalidOperationException">Called while bindings are updating or a commit is being applied.</exception>
    public void Commit()
    {
        if (_busy)
        {
            throw new InvalidOperationException("Commit cannot be called while bindings are updating or a commit is being applied.");
        }

        CommitNow();
    }

    // For a document that delivers its own events: commits what a listener changed, also inside a caller's batch. Skipped where a commit
    // cannot start, as for an event raised while one is being applied.
    internal void CommitAfterListener()
    {
        if (!_busy && !_flushing)
        {
            CommitNow();
        }
    }

    private IDocumentQueries Ask()
    {
        IDocumentQueries q = Queries ?? throw new InvalidOperationException("This backend answers no layout or focus queries (UiContext.Queries); check HasQueries.");
        if (_busy)
        {
            throw new InvalidOperationException("Layout and focus cannot be queried while bindings are updating or a commit is being applied; query from an event handler, OnMounted or a timer.");
        }

        CommitNow();
        return q;
    }

    /// <summary>Recomputes dirty bindings and commits everything recorded so far, inside or outside a batch.</summary>
    private void CommitNow()
    {
        if (!_flushing && _depth == 0)
        {
            Flush();
            return;
        }

        while (_dirty.Count > 0 || _pending.Count > 0 || _canvasQueue.Count > 0)
        {
            RunDirtyAll();
            ApplyPending();
            SubmitCanvases();
        }
    }

    private bool RunDirtyAll()
    {
        bool any = false;
        _busy = true;
        try
        {
            while (_dirty.Count > 0)
            {
                Component[] batch = [.. _dirty];
                _dirty.Clear();
                foreach (Component c in batch)
                {
                    c.RunDirty();
                }

                any = true;
            }
        }
        finally
        {
            _busy = false;
        }

        return any;
    }

    private bool ApplyPending()
    {
        if (_pending.Count == 0)
        {
            return false;
        }

        var set = new ChangeSet(++_sequence, [.. _pending]);
        _pending.Clear();
        _busy = true;
        try
        {
            _sink.Apply(set);
        }
        finally
        {
            _busy = false;
        }

        return true;
    }
}
