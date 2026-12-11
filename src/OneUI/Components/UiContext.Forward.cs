namespace OneUI.Components;

public sealed partial class UiContext
{
    // The (element, property) pairs whose inline declaration a parent component passed to a child's element. The child's own bindings of the
    // same property stop writing it, so the caller's value wins as long as the parent passes it. Null until a parent passes any style.
    private Dictionary<(int Node, string Property), int>? _forwardedStyles;

    internal void MarkForwardedStyle(int node, string property)
    {
        _forwardedStyles ??= [];
        _forwardedStyles[(node, property)] = _forwardedStyles.GetValueOrDefault((node, property)) + 1;
    }

    internal void UnmarkForwardedStyle(int node, string property)
    {
        if (_forwardedStyles is not null && _forwardedStyles.TryGetValue((node, property), out int n))
        {
            if (n <= 1)
            {
                _forwardedStyles.Remove((node, property));
            }
            else
            {
                _forwardedStyles[(node, property)] = n - 1;
            }
        }
    }

    internal bool IsForwardedStyle(int node, string property) => _forwardedStyles is not null && _forwardedStyles.ContainsKey((node, property));
}
