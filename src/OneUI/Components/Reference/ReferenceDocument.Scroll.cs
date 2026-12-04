using System.Globalization;

namespace OneUI.Components.Reference;

// Programmatic scrolling for the reference document, following CSSOM View ("scroll an element into view", Element.scrollTo, scrollBy).
// The document has no layout, so a test gives boxes (SetBox) as laid out at each container's preset scroll position (SetScrollMetrics);
// scrolling then shifts everything inside the container and GetBoundingClientRect/GetScrollMetrics read the result back.
// A scroll container is an element whose inline overflow-x or overflow-y is auto, scroll or hidden (hidden boxes scroll programmatically),
// or one a test gave metrics. Stylesheets, scroll-padding, scroll-margin, scroll snapping and the viewport's own scrolling are not modelled.
public sealed partial class ReferenceDocument
{
    private readonly Dictionary<int, (double X, double Y)> _scrollOffsets = [];

    private bool ScrollsOn(DomNode n, bool horizontal)
    {
        string? v = n.Style.GetValueOrDefault(horizontal ? "overflow-x" : "overflow-y");
        if (v is null && n.Style.TryGetValue("overflow", out string? shorthand))
        {
            // The shorthand gives x then y, and one keyword stands for both.
            string[] parts = shorthand.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            v = parts.Length == 0 ? null : parts[horizontal || parts.Length == 1 ? 0 : 1];
        }

        if (v is not null)
        {
            return v is "auto" or "scroll" or "hidden";
        }

        return _scrolls.ContainsKey(n.Id);
    }

    private (double X, double Y) CurrentScroll(DomNode n) =>
        _scrollOffsets.TryGetValue(n.Id, out (double X, double Y) o) ? o : _scrolls.TryGetValue(n.Id, out ScrollMetrics m) ? (m.ScrollLeft, m.ScrollTop) : (0, 0);

    private (double X, double Y) ScrollShift(DomNode n)
    {
        if (!n.IsElement || !_scrollOffsets.TryGetValue(n.Id, out (double X, double Y) o))
        {
            return (0, 0);
        }

        ScrollMetrics? preset = _scrolls.TryGetValue(n.Id, out ScrollMetrics m) ? m : null;
        return (o.X - (preset?.ScrollLeft ?? 0), o.Y - (preset?.ScrollTop ?? 0));
    }

    private static double ParseScroll(string? text, double whenMissing)
    {
        if (text is null)
        {
            return whenMissing;
        }

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
        {
            throw new ChangeSetException($"A scroll change carries \"{text}\", which is not a number.");
        }

        return double.IsFinite(v) ? v : 0;
    }

    private void SetScroll(DomNode n, double x, double y)
    {
        if (GetScrollMetrics(n.Id) is not { } m)
        {
            return;
        }

        double nx = ScrollsOn(n, true) ? Math.Clamp(x, 0, Math.Max(0, m.ScrollWidth - m.ClientWidth)) : m.ScrollLeft;
        double ny = ScrollsOn(n, false) ? Math.Clamp(y, 0, Math.Max(0, m.ScrollHeight - m.ClientHeight)) : m.ScrollTop;
        _scrollOffsets[n.Id] = (nx, ny);
    }

    private void ScrollRequested(DomNode n, string? left, string? top, bool by)
    {
        if (GetScrollMetrics(n.Id) is not { } m || (!ScrollsOn(n, true) && !ScrollsOn(n, false)))
        {
            return;
        }

        (double cx, double cy) = CurrentScroll(n);
        if (by)
        {
            SetScroll(n, cx + ParseScroll(left, 0), cy + ParseScroll(top, 0));
        }
        else
        {
            SetScroll(n, ParseScroll(left, cx), ParseScroll(top, cy));
        }
    }

    private static ScrollAlignment ParseAlignment(string? text) => text switch
    {
        "start" => ScrollAlignment.Start,
        "center" => ScrollAlignment.Center,
        "end" => ScrollAlignment.End,
        "nearest" => ScrollAlignment.Nearest,
        _ => throw new ChangeSetException($"\"{text}\" is not a scroll alignment (start, center, end or nearest)."),
    };

    private void ScrollIntoViewRequested(DomNode element, string? block, string? inline)
    {
        ScrollAlignment b = ParseAlignment(block), i = ParseAlignment(inline);
        if (GetBoundingClientRect(element.Id) is null)
        {
            return;
        }

        // Innermost container first; after each one scrolls, the element's box has moved, so it is read again for the next.
        for (DomNode? a = element.Parent; a is not null; a = a.Parent)
        {
            if (!a.IsElement || !(ScrollsOn(a, true) || ScrollsOn(a, false)) || GetBoundingClientRect(a.Id) is not { } box || GetScrollMetrics(a.Id) is not { } m
                || GetBoundingClientRect(element.Id) is not { } e)
            {
                continue;
            }

            double dy = Delta(b, e.Top, e.Bottom, box.Top, box.Top + m.ClientHeight);
            double dx = Delta(i, e.Left, e.Right, box.Left, box.Left + m.ClientWidth);
            (double cx, double cy) = CurrentScroll(a);
            SetScroll(a, cx + dx, cy + dy);
        }
    }

    // The distance to scroll along one axis: where the element's edges are minus where they should be (CSSOM View, step 10 of
    // "scroll an element into view", including the width comparisons of "nearest").
    private static double Delta(ScrollAlignment alignment, double eStart, double eEnd, double bStart, double bEnd)
    {
        switch (alignment)
        {
            case ScrollAlignment.Start:
                return eStart - bStart;
            case ScrollAlignment.End:
                return eEnd - bEnd;
            case ScrollAlignment.Center:
                return ((eStart + eEnd) / 2) - ((bStart + bEnd) / 2);
        }

        bool startOutside = eStart < bStart, endOutside = eEnd > bEnd;
        double eWidth = eEnd - eStart, bWidth = bEnd - bStart;
        if (startOutside && endOutside)
        {
            return 0;
        }

        if ((startOutside && eWidth < bWidth) || (endOutside && eWidth > bWidth))
        {
            return eStart - bStart;
        }

        if ((startOutside && eWidth > bWidth) || (endOutside && eWidth < bWidth))
        {
            return eEnd - bEnd;
        }

        return 0;
    }
}
