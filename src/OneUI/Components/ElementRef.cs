namespace OneUI.Components;

/// <summary>
/// A handle to one element of a component's template, bound by the <c>ref</c> attribute in markup
/// (<c>&lt;input ref="{Search}" /&gt;</c> with <c>ElementRef Search { get; } = new();</c>). It lets code ask the document to do
/// something to the element that state cannot express, such as moving keyboard focus there.
/// </summary>
/// <remarks>
/// A reference is unbound while its element does not exist: before the component is mounted and after it is removed. Use it from
/// <see cref="Component.OnMounted"/> or later, on the UI thread. An element inside a keyed list row binds the same reference once per
/// row; the one bound last is the current element, and removing an earlier row leaves it alone.
/// </remarks>
public sealed class ElementRef
{
    private UiContext? _context;
    private int _node;

    /// <summary>Creates an unbound reference.</summary>
    public ElementRef()
    {
    }

    /// <summary>The element's node id in the change sets, or 0 while the reference is unbound.</summary>
    public int Node => _node;

    /// <summary>Whether an element is bound.</summary>
    public bool IsBound => _node != 0;

    /// <summary>
    /// Asks the document to move keyboard focus to the element, as the DOM's <c>focus()</c> does: the request is part of the next
    /// commit, and does nothing if the element is not a focusable area (a control, a link with <c>href</c>, or an element with
    /// <c>tabindex</c>), is disabled or is hidden. Call on the UI thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">The reference is not bound to an element.</exception>
    public void Focus()
    {
        if (_context is null || _node == 0)
        {
            throw new InvalidOperationException("The element reference is not bound; use it after the component is mounted (OnMounted) and while its element exists.");
        }

        _context.Focus(_node);
    }

    internal void Bind(UiContext context, int node)
    {
        _context = context;
        _node = node;
    }

    internal void Unbind(int node)
    {
        if (_node == node)
        {
            _node = 0;
            _context = null;
        }
    }
}
