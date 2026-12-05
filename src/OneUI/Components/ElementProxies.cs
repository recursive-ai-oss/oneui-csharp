namespace OneUI.Components;

/// <summary>
/// Gives a component's template the typed C# object that stands for a script-defined custom element, for the tags that have a typed
/// proxy (a class marked with the <c>JsElement</c> attribute; see <c>docs/markup.md</c>). The script runtime implements it and the host
/// assigns it to <see cref="UiContext.ElementProxies"/>.
/// </summary>
public interface IElementProxyHost
{
    /// <summary>
    /// Returns the proxy for one element. The same node always gets the same object. Called on the UI thread, only after the commit that
    /// created the element has been applied by the document, so the host can map the node id to its element.
    /// </summary>
    /// <param name="node">The element's node id in the change sets.</param>
    /// <param name="tag">The element's tag name, which selects the proxy class.</param>
    /// <returns>The proxy; an instance of the class registered for <paramref name="tag"/>.</returns>
    object GetProxy(int node, string tag);
}

/// <summary>
/// A handle to one custom element of a component's template that has a typed proxy, bound by <c>ref</c> in markup
/// (<c>&lt;x-player ref="{Player}" /&gt;</c> with <c>ElementRef&lt;PlayerProxy&gt; Player { get; } = new();</c>). The plain
/// <see cref="ElementRef"/> abilities (focus, geometry, scrolling) are on <see cref="Element"/>.
/// </summary>
/// <typeparam name="TProxy">The proxy class of the element's tag.</typeparam>
/// <remarks>Bound while the element exists, like <see cref="ElementRef"/>; use it from <see cref="Component.OnMounted"/> or later, on the UI thread. The proxy is asked for only after the commit that created the element.</remarks>
public sealed class ElementRef<TProxy>
    where TProxy : class
{
    private readonly ElementRef _element = new();
    private string _tag = "";
    private bool _committed;

    /// <summary>Creates an unbound reference.</summary>
    public ElementRef()
    {
    }

    /// <summary>The element as a plain reference, for focus, geometry and scrolling. Bound and unbound together with this reference.</summary>
    public ElementRef Element => _element;

    /// <summary>The element's node id in the change sets, or 0 while unbound.</summary>
    public int Node => _element.Node;

    /// <summary>Whether an element is bound.</summary>
    public bool IsBound => _element.IsBound;

    /// <summary>The element's proxy, from <see cref="UiContext.ElementProxies"/>.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound, the element's creating commit has not been applied yet, or the host provides no proxy for the element.</exception>
    /// <exception cref="InvalidCastException">The host's object is not a <typeparamref name="TProxy"/>.</exception>
    public TProxy Proxy =>
        _element.Context is { } context && _element.IsBound
            ? _committed
                ? (TProxy)context.GetProxy(_element.Node, _tag)
                : throw new InvalidOperationException("The element has not been committed yet; read the proxy from OnMounted or later, not while the template is being built.")
            : throw new InvalidOperationException("The element reference is not bound; use it after the component is mounted (OnMounted) and while its element exists.");

    internal void Bind(UiContext context, int node, string tag)
    {
        _tag = tag;
        _committed = false;
        _element.Bind(context, node);
        context.AfterCommit(() =>
        {
            if (_element.IsBound && _element.Node == node)
            {
                _committed = true;
            }
        });
    }

    internal void Unbind(int node)
    {
        _element.Unbind(node);
        if (!_element.IsBound)
        {
            _committed = false;
        }
    }
}
