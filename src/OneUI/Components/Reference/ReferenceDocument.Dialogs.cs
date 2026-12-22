using System.Linq;

namespace OneUI.Components.Reference;

// Dialogs, popovers and fullscreen as the HTML and Fullscreen standards describe them, closely enough that component tests see the same
// attributes, pseudo-class state and events a browser gives. There is no top layer, backdrop or inertness: those are painting and hit
// testing, which a real backend owns.
public sealed partial class ReferenceDocument
{
    /// <summary>The element that is in fullscreen (<c>document.fullscreenElement</c>), or <see langword="null"/>.</summary>
    public DomNode? FullscreenElement { get; private set; }

    /// <inheritdoc />
    public ElementState? GetElementState(int node)
    {
        if (Node(node) is not { IsElement: true } n)
        {
            return null;
        }

        return new ElementState(
            IsAttached(n),
            IsDialog(n),
            IsDialog(n) && n.GetAttribute("open") is not null,
            n.IsModal,
            PopoverKind(n),
            n.IsPopoverOpen,
            n.GetProperty("returnValue") ?? "",
            ReferenceEquals(n, FullscreenElement));
    }

    private static bool IsDialog(DomNode n) => n.Tag == "dialog" && !n.IsSvg;

    // The popover attribute's state: absent is no popover, the empty string is auto and an unknown value is manual, as the HTML Standard says.
    private static string? PopoverKind(DomNode n) => n.GetAttribute("popover")?.ToLowerInvariant() switch
    {
        null => null,
        "" or "auto" => "auto",
        "hint" => "hint",
        _ => "manual",
    };

    private void QueueEvent(DomNode n, string type) =>
        _focusEvents.Add(() => Dispatch(n, new DomEvent(type) { Target = n.Id }));

    private void ShowDialogRequested(DomNode n, bool modal)
    {
        if (n.GetAttribute("open") is not null)
        {
            return;
        }

        n.SetAttr("open", "");
        n.IsModalDialog = modal;
        if (modal && FirstTabbable(n) is { } first)
        {
            MoveFocus(first);
        }
    }

    private void CloseDialogRequested(DomNode n, string? returnValue)
    {
        if (n.GetAttribute("open") is null)
        {
            return;
        }

        n.RemoveAttr("open");
        n.IsModalDialog = false;
        if (returnValue is not null)
        {
            n.SetProp("returnValue", returnValue);
        }

        if (ActiveElement is { } a && Contains(n.Id, a.Id))
        {
            MoveFocus(null);
        }

        QueueEvent(n, "close");
    }

    private static DomNode? FirstTabbable(DomNode scope) => TabOrder(scope).FirstOrDefault();

    private void SetPopover(DomNode n, bool show)
    {
        if (PopoverKind(n) is not { } kind || n.IsPopoverOpen == show)
        {
            return;
        }

        if (show)
        {
            if (!IsAttached(n))
            {
                return;
            }

            // An auto popover closes the other auto popovers that do not contain it, as a light-dismiss stack does.
            if (kind == "auto")
            {
                foreach (DomNode other in _nodes.Values.Where(o => o.IsPopoverOpen && !ReferenceEquals(o, n) && PopoverKind(o) == "auto" && !IsInclusiveAncestor(o, n)).ToList())
                {
                    SetPopover(other, false);
                }
            }
        }

        // beforetoggle comes before the change, toggle after it, both queued so handlers see the settled document.
        QueueEvent(n, "beforetoggle");
        n.IsPopoverOpen = show;
        QueueEvent(n, "toggle");
    }

    private static bool IsInclusiveAncestor(DomNode ancestor, DomNode node)
    {
        for (DomNode? p = node; p is not null; p = p.Parent)
        {
            if (ReferenceEquals(p, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private void FullscreenRequested(DomNode n)
    {
        if (!IsAttached(n) || ReferenceEquals(n, FullscreenElement))
        {
            QueueEvent(n, IsAttached(n) ? "fullscreenchange" : "fullscreenerror");
            return;
        }

        FullscreenElement = n;
        QueueEvent(n, "fullscreenchange");
    }

    private void ExitFullscreenRequested()
    {
        if (FullscreenElement is { } n)
        {
            FullscreenElement = null;
            QueueEvent(n, "fullscreenchange");
        }
    }
}
