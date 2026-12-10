using OneUI.Media;

namespace OneUI.Components.Reference;

public sealed partial class ReferenceDocument
{
    private readonly Dictionary<int, MediaState> _media = [];

    /// <summary>
    /// A stand-in for the media elements of a real backend: each <c>audio</c> or <c>video</c> element is a 60 s clip that is loaded at once and plays
    /// when told, without a clock. Commands change the state and raise the events a real element raises for them (<c>play</c>, <c>pause</c>,
    /// <c>volumechange</c>, <c>ratechange</c>, <c>seeking</c> and <c>seeked</c>, <c>timeupdate</c>), so a component's handlers can be tested.
    /// </summary>
    /// <param name="node">The element's node id.</param>
    /// <returns>The state, or <see langword="null"/> when the node is no media element.</returns>
    public MediaState? GetMediaState(int node)
    {
        if (!_nodes.TryGetValue(node, out DomNode? n) || n.Tag is not ("audio" or "video"))
        {
            return null;
        }

        return _media.TryGetValue(node, out MediaState s)
            ? s
            : new MediaState(0, 60, true, false, false, 1, n.GetAttribute("muted") is not null, 1, n.GetAttribute("loop") is not null, 4, 0, 0, MediaErrorKind.None, false);
    }

    /// <inheritdoc/>
    public bool Control(int node, MediaCommand command, double value = 0)
    {
        if (GetMediaState(node) is not { } s || Context is null)
        {
            return false;
        }

        DomNode n = _nodes[node];
        string[] events;
        switch (command)
        {
            case MediaCommand.Play:
                s = s with { Paused = false, Ended = false };
                events = ["play", "playing"];
                break;
            case MediaCommand.Pause:
                s = s with { Paused = true };
                events = ["pause"];
                break;
            case MediaCommand.Load:
                s = s with { CurrentTime = 0, Paused = true, Ended = false };
                events = ["emptied", "loadstart", "loadedmetadata", "canplay"];
                break;
            case MediaCommand.SetCurrentTime:
                s = s with { CurrentTime = Math.Clamp(value, 0, s.Duration), Ended = false };
                events = ["seeking", "seeked", "timeupdate"];
                break;
            case MediaCommand.SetVolume:
                s = s with { Volume = Math.Clamp(value, 0, 1) };
                events = ["volumechange"];
                break;
            case MediaCommand.SetMuted:
                s = s with { Muted = value != 0 };
                events = ["volumechange"];
                break;
            case MediaCommand.SetPlaybackRate:
                s = s with { PlaybackRate = value };
                events = ["ratechange"];
                break;
            case MediaCommand.SetLoop:
                s = s with { Loop = value != 0 };
                events = [];
                break;
            case MediaCommand.EnterFullscreen:
            case MediaCommand.ExitFullscreen:
                if (n.Tag != "video")
                {
                    return false;
                }

                s = s with { Fullscreen = command == MediaCommand.EnterFullscreen };
                events = [];
                break;
            default:
                return false;
        }

        _media[node] = s;
        foreach (string type in events)
        {
            if (n.Listens(type))
            {
                Context.Dispatch(node, new DomEvent(type) { Target = node });
            }
        }

        return true;
    }
}
