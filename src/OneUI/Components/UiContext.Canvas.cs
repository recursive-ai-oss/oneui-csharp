using OneUI.Canvas;

namespace OneUI.Components;

public sealed partial class UiContext
{
    private readonly Dictionary<int, CanvasContext2D> _canvases = [];
    private readonly List<CanvasContext2D> _canvasQueue = [];

    // Frames closed early because a later command reads their canvas; they go out first, at the next submit.
    private readonly List<CanvasFrame> _sealedFrames = [];
    private ICanvasHost? _canvasHost;
    private bool _canvasHostSet;

    /// <summary>
    /// Where canvas drawing goes. Defaults to the sink when it implements <see cref="ICanvasHost"/>; set it to supply a host separately, or
    /// to <see langword="null"/> for none. Without a host drawing is recorded and dropped at each commit, and
    /// <see cref="CanvasContext2D.MeasureText(string)"/> and <see cref="CanvasContext2D.GetImageData(int, int, int, int)"/> throw
    /// <see cref="CanvasUnavailableException"/>. Set on the UI thread.
    /// </summary>
    public ICanvasHost? CanvasHost
    {
        get => _canvasHostSet ? _canvasHost : _sink as ICanvasHost;
        set
        {
            _canvasHost = value;
            _canvasHostSet = true;
        }
    }

    /// <summary>
    /// The 2D drawing context of a <c>canvas</c> element this context created (<c>getContext("2d")</c>): the same object on every call while the
    /// element exists. Drawing is sent to <see cref="CanvasHost"/> with the commit of the batch it happens in.
    /// </summary>
    /// <param name="node">The element id.</param>
    /// <returns>The context.</returns>
    /// <exception cref="InvalidOperationException">The node is not a <c>canvas</c> element of this context, or was removed.</exception>
    public CanvasContext2D GetCanvas2D(int node) => GetCanvas2D(node, null);

    /// <summary>
    /// <see cref="GetCanvas2D(int)"/> with the settings of <c>getContext("2d", settings)</c>. The first call for a canvas fixes its settings
    /// (<c>alpha</c>, <c>colorSpace</c>, <c>willReadFrequently</c>, <c>desynchronized</c>), which the backend reads from
    /// <see cref="CanvasFrame.Settings"/>; later calls return the same context and their settings are ignored, as in the HTML Standard.
    /// </summary>
    /// <param name="node">The element id.</param>
    /// <param name="settings">The settings, or <see langword="null"/> for the defaults.</param>
    /// <returns>The context.</returns>
    /// <exception cref="InvalidOperationException">The node is not a <c>canvas</c> element of this context, or was removed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The colour space is not a defined value.</exception>
    public CanvasContext2D GetCanvas2D(int node, CanvasContextSettings? settings)
    {
        CanvasContext2D c = _canvases.TryGetValue(node, out CanvasContext2D? found) ? found : throw new InvalidOperationException("Node " + node + " is not a canvas element of this context (or it was removed).");
        c.ApplySettings(settings);
        return c;
    }

    // The focus query a canvas asks for drawFocusIfNeeded: null when the backend answers none or a commit is being applied.
    internal IDocumentQueries? TryQueries()
    {
        if (Queries is not { } q || _busy)
        {
            return null;
        }

        CommitNow();
        return q;
    }

    internal void ForgetCanvas(int node)
    {
        if (_canvases.Remove(node, out CanvasContext2D? c))
        {
            _canvasQueue.Remove(c);
            _sealedFrames.RemoveAll(f => f.Node == node);
        }
    }

    // Called before a command that reads another canvas (or this one) is recorded. A host replays whole frames, so when the source has
    // commands waiting, everything waiting becomes frames that precede the command, in the order the canvases were queued.
    internal void SealCanvasFramesBeforeReading(CanvasImageSource source)
    {
        if (source.Kind != CanvasImageSourceKind.Element || !_canvases.TryGetValue(source.Node, out CanvasContext2D? canvas) || !canvas.IsQueued)
        {
            return;
        }

        foreach (CanvasContext2D waiting in _canvasQueue)
        {
            if (waiting.Drain() is { } frame)
            {
                _sealedFrames.Add(frame);
            }
        }

        _canvasQueue.Clear();
    }

    internal void CanvasChanged(CanvasContext2D canvas)
    {
        QueueCanvas(canvas);
        if (!InBatch)
        {
            Flush();
        }
    }

    private void QueueCanvas(CanvasContext2D canvas)
    {
        if (!canvas.IsQueued)
        {
            canvas.QueueMark();
            _canvasQueue.Add(canvas);
        }
    }

    // Called by Record before a change is queued: tracks canvas elements and the attributes that replace their bitmap.
    private void ObserveCanvas(in Change c)
    {
        switch (c.Kind)
        {
            case ChangeKind.CreateElement when c.Name == "canvas":
                _canvases[c.Node] = new CanvasContext2D(this, c.Node);
                break;
            case ChangeKind.SetAttribute or ChangeKind.RemoveAttribute when _canvases.Count > 0 && c.Name is "width" or "height":
                if (_canvases.TryGetValue(c.Node, out CanvasContext2D? canvas))
                {
                    canvas.AttributeChanged(c.Name!, c.Kind == ChangeKind.SetAttribute ? c.Value : null);
                    QueueCanvas(canvas);
                }

                break;
            case ChangeKind.Remove when _canvases.Count > 0:
                ForgetCanvas(c.Node);
                break;
        }
    }

    private bool SubmitCanvases()
    {
        if (_canvasQueue.Count == 0 && _sealedFrames.Count == 0)
        {
            return false;
        }

        CanvasContext2D[] queue = [.. _canvasQueue];
        CanvasFrame[] sealedFrames = [.. _sealedFrames];
        _canvasQueue.Clear();
        _sealedFrames.Clear();
        ICanvasHost? host = CanvasHost;
        _busy = true;
        try
        {
            foreach (CanvasFrame frame in sealedFrames)
            {
                host?.SubmitCanvas(frame);
            }

            foreach (CanvasContext2D canvas in queue)
            {
                CanvasFrame? frame = canvas.Drain();
                if (frame is not null && host is not null)
                {
                    host.SubmitCanvas(frame);
                }
            }
        }
        finally
        {
            _busy = false;
        }

        return true;
    }

    internal ICanvasHost CanvasHostForQuery()
    {
        ICanvasHost host = CanvasHost ?? throw new CanvasUnavailableException("This backend draws no canvases (UiContext.CanvasHost).");
        if (_busy)
        {
            throw new InvalidOperationException("Canvas text and pixels cannot be queried while bindings are updating or a commit is being applied; query from an event handler, OnMounted or a timer.");
        }

        CommitNow();
        return host;
    }
}
