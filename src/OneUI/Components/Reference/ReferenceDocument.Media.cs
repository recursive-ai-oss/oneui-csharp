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
            : new MediaState(0, 60, true, false, false, 1, n.GetAttribute("muted") is not null, 1, n.GetAttribute("loop") is not null, 4, 0, 0, MediaErrorKind.None, false,
                DisablePictureInPicture: n.GetAttribute("disablepictureinpicture") is not null, CurrentSrc: n.GetAttribute("src") ?? "",
                Buffered: [new TimeRange(0, 60)], Seekable: [new TimeRange(0, 60)]);
    }

    /// <inheritdoc/>
    public string CanPlayType(int node, string type) =>
        type.StartsWith("video/mp4", StringComparison.OrdinalIgnoreCase) || type.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ? "maybe" : "";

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
                s = s with { CurrentTime = 0, Paused = true, Ended = false, PlaybackRate = s.DefaultPlaybackRate };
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
            case MediaCommand.RequestPictureInPicture:
                if (n.Tag != "video" || s.DisablePictureInPicture)
                {
                    return false;
                }

                if (s.PictureInPicture)
                {
                    return true;
                }

                // One element is in the window at a time; the one that was in it leaves first.
                foreach ((int other, MediaState os) in new List<KeyValuePair<int, MediaState>>(_media))
                {
                    if (other != node && os.PictureInPicture)
                    {
                        _media[other] = os with { PictureInPicture = false };
                        Raise(other, "leavepictureinpicture");
                    }
                }

                s = s with { PictureInPicture = true };
                events = ["enterpictureinpicture"];
                break;
            case MediaCommand.ExitPictureInPicture:
                if (!s.PictureInPicture)
                {
                    return false;
                }

                s = s with { PictureInPicture = false };
                events = ["leavepictureinpicture"];
                break;
            case MediaCommand.SetDefaultPlaybackRate:
                s = s with { DefaultPlaybackRate = value };
                events = ["ratechange"];
                break;
            case MediaCommand.SetPreservesPitch:
                s = s with { PreservesPitch = value != 0 };
                events = [];
                break;
            case MediaCommand.SetDisablePictureInPicture:
                if (n.Tag != "video")
                {
                    return false;
                }

                events = value != 0 && s.PictureInPicture ? ["leavepictureinpicture"] : [];
                s = s with { DisablePictureInPicture = value != 0, PictureInPicture = s.PictureInPicture && value == 0 };
                break;
            case MediaCommand.FastSeek:
                s = s with { CurrentTime = Math.Clamp(value, 0, s.Duration), Ended = false };
                events = ["seeking", "seeked", "timeupdate"];
                break;
            default:
                return false;
        }

        _media[node] = s;
        foreach (string type in events)
        {
            Raise(node, type);
        }

        return true;

        void Raise(int target, string type)
        {
            if (Context is { } ctx && _nodes[target].Listens(type))
            {
                ctx.Dispatch(target, new DomEvent(type) { Target = target });
            }
        }
    }
}
