using OneUI.Media;

namespace OneUI.Components;

public sealed partial class UiContext
{
    private IMediaHost? _mediaHost;
    private bool _mediaHostSet;

    /// <summary>
    /// Where media commands go and media state is read from. Defaults to the sink when it implements <see cref="IMediaHost"/>; set it to supply a
    /// host separately, or to <see langword="null"/> for none. Set and read on the UI thread.
    /// </summary>
    public IMediaHost? MediaHost
    {
        get => _mediaHostSet ? _mediaHost : _sink as IMediaHost;
        set
        {
            _mediaHost = value;
            _mediaHostSet = true;
        }
    }

    internal MediaState ReadMedia(int node)
    {
        IMediaHost host = MediaHostForCall();
        return host.GetMediaState(node) ?? throw new InvalidOperationException("Node " + node + " is not an audio or video element.");
    }

    internal bool ControlMedia(int node, MediaCommand command, double value)
    {
        IMediaHost host = MediaHostForCall();
        return host.Control(node, command, value);
    }

    internal string CanPlayMedia(int node, string type) => MediaHostForCall().CanPlayType(node, type);

    private IMediaHost MediaHostForCall()
    {
        IMediaHost host = MediaHost ?? throw new InvalidOperationException("This backend plays no media (UiContext.MediaHost).");
        if (_busy)
        {
            throw new InvalidOperationException("Media cannot be controlled while bindings are updating or a commit is being applied; call from an event handler, OnMounted or a timer.");
        }

        // The element has to exist in the backend before it can be asked about.
        CommitNow();
        return host;
    }
}
