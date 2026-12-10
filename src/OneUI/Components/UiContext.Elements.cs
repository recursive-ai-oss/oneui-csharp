namespace OneUI.Components;

// Dialog, popover and fullscreen commands. Each is one change in the next commit; the exceptions the HTML Standard lists are decided here,
// from the backend's state at the time of the call, so a backend only ever sees a command that is valid.
public sealed partial class UiContext
{
    /// <summary>
    /// The dialog, popover and fullscreen state of an element as the backend has it now. Commits pending changes first.
    /// </summary>
    /// <param name="node">The element id.</param>
    /// <returns>The state, or <see langword="null"/> when the node is unknown to the backend.</returns>
    /// <exception cref="InvalidOperationException">The backend answers no queries or does not track this state, or bindings are updating.</exception>
    public ElementState? GetElementState(int node) => Ask().GetElementState(node);

    // The state for a check, or null when this backend cannot say; the command is then recorded as asked.
    private ElementState? Peek(int node)
    {
        if (Queries is null)
        {
            return null;
        }

        return Ask().GetElementState(node);
    }

    /// <summary>Opens a dialog as a modal, as <c>dialog.showModal()</c> does. Does nothing when it is already open as a modal.</summary>
    /// <param name="node">The dialog's id. Call on the UI thread.</param>
    /// <exception cref="DomException"><c>NotSupportedError</c> when the element is no dialog; <c>InvalidStateError</c> when it is open but not modal, is not in the document, or is a showing popover.</exception>
    public void ShowModal(int node)
    {
        if (Peek(node) is { } s)
        {
            RequireDialog(s);
            if (s.DialogOpen)
            {
                if (s.Modal)
                {
                    return;
                }

                throw new DomException("InvalidStateError", "The dialog is already open and not modal; close it first, or open it with Show().");
            }

            if (!s.Connected)
            {
                throw new DomException("InvalidStateError", "The dialog is not in the document; showModal() needs it connected.");
            }

            if (s.PopoverOpen)
            {
                throw new DomException("InvalidStateError", "The dialog is a showing popover; hide it before showModal().");
            }
        }

        Record(new Change(ChangeKind.ShowModal, node));
    }

    /// <summary>Opens a dialog without making it modal, as <c>dialog.show()</c> does. Does nothing when it is already open that way.</summary>
    /// <param name="node">The dialog's id. Call on the UI thread.</param>
    /// <exception cref="DomException"><c>NotSupportedError</c> when the element is no dialog; <c>InvalidStateError</c> when it is open as a modal or is a showing popover.</exception>
    public void ShowDialog(int node)
    {
        if (Peek(node) is { } s)
        {
            RequireDialog(s);
            if (s.DialogOpen)
            {
                if (!s.Modal)
                {
                    return;
                }

                throw new DomException("InvalidStateError", "The dialog is open as a modal; close it first.");
            }

            if (s.PopoverOpen)
            {
                throw new DomException("InvalidStateError", "The dialog is a showing popover; hide it before show().");
            }
        }

        Record(new Change(ChangeKind.ShowDialog, node));
    }

    /// <summary>Closes a dialog, as <c>dialog.close(returnValue)</c> does. Does nothing when it is not open.</summary>
    /// <param name="node">The dialog's id. Call on the UI thread.</param>
    /// <param name="returnValue">The new <c>returnValue</c>, or <see langword="null"/> to leave it.</param>
    /// <exception cref="DomException"><c>NotSupportedError</c> when the element is no dialog.</exception>
    public void CloseDialog(int node, string? returnValue = null)
    {
        if (Peek(node) is { } s)
        {
            RequireDialog(s);
            if (!s.DialogOpen)
            {
                return;
            }
        }

        Record(new Change(ChangeKind.CloseDialog, node, Value: returnValue));
    }

    /// <summary>Shows a popover, as <c>element.showPopover()</c> does. Does nothing when it is already showing.</summary>
    /// <param name="node">The element's id. Call on the UI thread.</param>
    /// <exception cref="DomException"><c>NotSupportedError</c> when the element has no <c>popover</c> attribute; <c>InvalidStateError</c> when it is not in the document or is an open dialog.</exception>
    public void ShowPopover(int node)
    {
        if (Peek(node) is { } s)
        {
            RequirePopover(s);
            if (s.PopoverOpen)
            {
                return;
            }

            RequirePopoverShowable(s);
        }

        Record(new Change(ChangeKind.ShowPopover, node));
    }

    /// <summary>Hides a popover, as <c>element.hidePopover()</c> does. Does nothing when it is not showing.</summary>
    /// <param name="node">The element's id. Call on the UI thread.</param>
    /// <exception cref="DomException"><c>NotSupportedError</c> when the element has no <c>popover</c> attribute.</exception>
    public void HidePopover(int node)
    {
        if (Peek(node) is { } s)
        {
            RequirePopover(s);
            if (!s.PopoverOpen)
            {
                return;
            }
        }

        Record(new Change(ChangeKind.HidePopover, node));
    }

    /// <summary>Shows a hidden popover or hides a showing one, as <c>element.togglePopover(force)</c> does.</summary>
    /// <param name="node">The element's id. Call on the UI thread.</param>
    /// <param name="force"><see langword="true"/> to only show, <see langword="false"/> to only hide, <see langword="null"/> to flip.</param>
    /// <returns>Whether the popover is showing afterwards.</returns>
    /// <exception cref="DomException"><c>NotSupportedError</c> when the element has no <c>popover</c> attribute; <c>InvalidStateError</c> when it has to be shown but is not in the document or is an open dialog.</exception>
    /// <exception cref="InvalidOperationException">The backend does not track popover state, so the result is unknown.</exception>
    public bool TogglePopover(int node, bool? force = null)
    {
        ElementState s = Peek(node) ?? throw new InvalidOperationException("This backend does not report popover state (IDocumentQueries.GetElementState), so TogglePopover cannot say whether the popover is showing.");
        RequirePopover(s);
        bool show = force ?? !s.PopoverOpen;
        if (show == s.PopoverOpen)
        {
            return s.PopoverOpen;
        }

        if (show)
        {
            RequirePopoverShowable(s);
        }

        Record(new Change(ChangeKind.TogglePopover, node, Value: force is null ? null : force.Value ? "true" : "false"));
        return show;
    }

    /// <summary>Asks to show an element in fullscreen, as <c>element.requestFullscreen()</c> does. The outcome arrives as <c>fullscreenchange</c> or <c>fullscreenerror</c> on the element.</summary>
    /// <param name="node">The element's id. Call on the UI thread.</param>
    public void RequestFullscreen(int node) => Record(new Change(ChangeKind.RequestFullscreen, node));

    /// <summary>Leaves fullscreen, as <c>document.exitFullscreen()</c> does. Does nothing when nothing is fullscreen.</summary>
    public void ExitFullscreen() => Record(new Change(ChangeKind.ExitFullscreen, 0));

    private static void RequireDialog(ElementState s)
    {
        if (!s.IsDialog)
        {
            throw new DomException("NotSupportedError", "The element is not a dialog.");
        }
    }

    private static void RequirePopover(ElementState s)
    {
        if (s.Popover is null)
        {
            throw new DomException("NotSupportedError", "The element has no popover attribute; add popover to it in the template.");
        }
    }

    private static void RequirePopoverShowable(ElementState s)
    {
        if (!s.Connected)
        {
            throw new DomException("InvalidStateError", "The popover is not in the document; show it after it is mounted.");
        }

        if (s.IsDialog && s.DialogOpen)
        {
            throw new DomException("InvalidStateError", "The element is an open dialog; close it before showing it as a popover.");
        }
    }
}
