namespace OneUI.Media;

/// <summary>Why a media element could not play its resource; the values of the DOM's <c>MediaError.code</c>.</summary>
public enum MediaErrorKind
{
    /// <summary>No error.</summary>
    None = 0,

    /// <summary>The fetch was aborted by the user agent at the person's request.</summary>
    Aborted = 1,

    /// <summary>The resource could not be fetched.</summary>
    Network = 2,

    /// <summary>The resource was found but could not be decoded.</summary>
    Decode = 3,

    /// <summary>The resource, or its format or codec, is not supported.</summary>
    SrcNotSupported = 4,
}

/// <summary>What a media element is asked to do; see <see cref="IMediaHost.Control"/>.</summary>
public enum MediaCommand
{
    /// <summary><c>play()</c>.</summary>
    Play,

    /// <summary><c>pause()</c>.</summary>
    Pause,

    /// <summary><c>load()</c>: choose the resource again.</summary>
    Load,

    /// <summary>Assign <c>currentTime</c> (seconds).</summary>
    SetCurrentTime,

    /// <summary>Assign <c>volume</c> (0 to 1).</summary>
    SetVolume,

    /// <summary>Assign <c>muted</c> (1 muted, 0 not).</summary>
    SetMuted,

    /// <summary>Assign <c>playbackRate</c> (above 0).</summary>
    SetPlaybackRate,

    /// <summary>Assign <c>loop</c> (1 or 0).</summary>
    SetLoop,

    /// <summary><c>requestFullscreen()</c> on a video (the value is ignored).</summary>
    EnterFullscreen,

    /// <summary>Leave fullscreen (the value is ignored).</summary>
    ExitFullscreen,
}

/// <summary>The state of one <c>audio</c> or <c>video</c> element at the moment it was read: the DOM's <c>HTMLMediaElement</c> properties.</summary>
/// <param name="CurrentTime">Seconds.</param>
/// <param name="Duration">Seconds; 0 while unknown.</param>
/// <param name="Paused"><c>paused</c>.</param>
/// <param name="Ended"><c>ended</c>.</param>
/// <param name="Seeking"><c>seeking</c>.</param>
/// <param name="Volume">0 to 1.</param>
/// <param name="Muted"><c>muted</c>.</param>
/// <param name="PlaybackRate"><c>playbackRate</c>.</param>
/// <param name="Loop"><c>loop</c>.</param>
/// <param name="ReadyState"><c>readyState</c>, 0 (nothing) to 4 (enough data).</param>
/// <param name="VideoWidth">Intrinsic width in pixels of a video; 0 for audio or before the metadata.</param>
/// <param name="VideoHeight">Intrinsic height in pixels of a video; 0 for audio or before the metadata.</param>
/// <param name="Error">The element's error, or <see cref="MediaErrorKind.None"/>.</param>
/// <param name="Fullscreen">Whether the element is shown fullscreen.</param>
public readonly record struct MediaState(
    double CurrentTime,
    double Duration,
    bool Paused,
    bool Ended,
    bool Seeking,
    double Volume,
    bool Muted,
    double PlaybackRate,
    bool Loop,
    int ReadyState,
    int VideoWidth,
    int VideoHeight,
    MediaErrorKind Error,
    bool Fullscreen);

/// <summary>
/// What a backend provides so components can drive <c>audio</c> and <c>video</c> elements. The native app and the browser bridge implement it;
/// set it on <see cref="Components.UiContext.MediaHost"/>, or let the change sink implement it. All calls are on the UI thread, after the commit
/// that created the element has been applied.
/// </summary>
public interface IMediaHost
{
    /// <summary>Reads an element's state.</summary>
    /// <param name="node">The element's node id.</param>
    /// <returns>The state, or <see langword="null"/> when the node is no <c>audio</c> or <c>video</c> element.</returns>
    MediaState? GetMediaState(int node);

    /// <summary>Does what <paramref name="command"/> says to an element. A play request the system refuses ends in the element's <c>error</c> event, not an exception.</summary>
    /// <param name="node">The element's node id.</param>
    /// <param name="command">What to do.</param>
    /// <param name="value">The argument of the commands that take one; otherwise ignored.</param>
    /// <returns>Whether the element took the command (false: no such element, or fullscreen is unavailable).</returns>
    bool Control(int node, MediaCommand command, double value = 0);
}

/// <summary>
/// The C# face of one <c>audio</c> or <c>video</c> element of a component's template, from <see cref="Components.ElementRef.Media"/>: the
/// <c>HTMLMediaElement</c> properties and methods, with the media events (<c>on:timeupdate</c>, <c>on:ended</c>, ...) arriving in the template as for any element.
/// </summary>
public sealed class MediaElement
{
    private readonly Components.UiContext _ui;
    private readonly int _node;

    internal MediaElement(Components.UiContext ui, int node)
    {
        _ui = ui;
        _node = node;
    }

    /// <summary>The element's state now (its properties read together).</summary>
    /// <exception cref="InvalidOperationException">The element is not an <c>audio</c> or <c>video</c> element, or the backend plays no media.</exception>
    public MediaState State => _ui.ReadMedia(_node);

    /// <summary>Plays from the current position, as <c>play()</c> does; <see cref="Paused"/> turns false at once and <c>playing</c> follows when data is there.</summary>
    public void Play() => _ui.ControlMedia(_node, MediaCommand.Play, 0);

    /// <summary>Pauses, as <c>pause()</c> does.</summary>
    public void Pause() => _ui.ControlMedia(_node, MediaCommand.Pause, 0);

    /// <summary>Chooses the resource again, as <c>load()</c> does.</summary>
    public void Load() => _ui.ControlMedia(_node, MediaCommand.Load, 0);

    /// <summary>The playback position in seconds; assigning seeks.</summary>
    /// <exception cref="InvalidOperationException">The element is no media element, or the backend plays no media.</exception>
    public double CurrentTime
    {
        get => State.CurrentTime;
        set => _ui.ControlMedia(_node, MediaCommand.SetCurrentTime, value);
    }

    /// <summary>The length in seconds; 0 while unknown.</summary>
    public double Duration => State.Duration;

    /// <summary>Whether playback is paused (true before the first play).</summary>
    public bool Paused => State.Paused;

    /// <summary>Whether playback reached the end.</summary>
    public bool Ended => State.Ended;

    /// <summary>The volume, 0 to 1; assigning sets it (values outside the range are clamped).</summary>
    public double Volume
    {
        get => State.Volume;
        set => _ui.ControlMedia(_node, MediaCommand.SetVolume, Math.Clamp(value, 0, 1));
    }

    /// <summary>Whether sound is muted; assigning sets it.</summary>
    public bool Muted
    {
        get => State.Muted;
        set => _ui.ControlMedia(_node, MediaCommand.SetMuted, value ? 1 : 0);
    }

    /// <summary>The playback speed, 1 is normal; assigning sets it (it must be above 0).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Assigning a value that is not above 0.</exception>
    public double PlaybackRate
    {
        get => State.PlaybackRate;
        set
        {
            if (!(value > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "The playback rate must be above 0.");
            }

            _ui.ControlMedia(_node, MediaCommand.SetPlaybackRate, value);
        }
    }

    /// <summary>Whether playback starts again at the end; assigning sets it.</summary>
    public bool Loop
    {
        get => State.Loop;
        set => _ui.ControlMedia(_node, MediaCommand.SetLoop, value ? 1 : 0);
    }

    /// <summary>Asks for the video to be shown fullscreen (the window, where there is one, takes the whole screen).</summary>
    /// <returns>Whether the backend took the request.</returns>
    public bool EnterFullscreen() => _ui.ControlMedia(_node, MediaCommand.EnterFullscreen, 0);

    /// <summary>Leaves fullscreen.</summary>
    /// <returns>Whether the backend took the request.</returns>
    public bool ExitFullscreen() => _ui.ControlMedia(_node, MediaCommand.ExitFullscreen, 0);
}
