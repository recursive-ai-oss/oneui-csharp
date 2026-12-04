using System.Globalization;

namespace OneUI.Components;

/// <summary>Where scrolling puts an element inside a scroll container on one axis (CSSOM View, <c>ScrollLogicalPosition</c>).</summary>
public enum ScrollAlignment
{
    /// <summary>The element's start edge meets the container's start edge.</summary>
    Start,

    /// <summary>The element's middle meets the container's middle.</summary>
    Center,

    /// <summary>The element's end edge meets the container's end edge.</summary>
    End,

    /// <summary>The smallest scroll that brings the element in: none when it is already visible.</summary>
    Nearest,
}

/// <summary>How a scroll is performed (CSSOM View, <c>ScrollBehavior</c>).</summary>
public enum ScrollBehavior
{
    /// <summary>Whatever the container's <c>scroll-behavior</c> says.</summary>
    Auto,

    /// <summary>Jump to the position at once.</summary>
    Instant,

    /// <summary>Animate to the position. A backend that does not animate (the reference document) jumps.</summary>
    Smooth,
}

/// <summary>The text forms the scroll changes carry; shared by the producer and the reference sink.</summary>
internal static class ScrollText
{
    internal static string Alignment(ScrollAlignment a) => a switch
    {
        ScrollAlignment.Start => "start",
        ScrollAlignment.Center => "center",
        ScrollAlignment.End => "end",
        ScrollAlignment.Nearest => "nearest",
        _ => throw new ArgumentOutOfRangeException(nameof(a)),
    };

    internal static string? Number(double? v) => v is null ? null : (double.IsFinite(v.Value) ? v.Value : 0).ToString("R", CultureInfo.InvariantCulture);
}
