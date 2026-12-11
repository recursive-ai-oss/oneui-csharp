using System.ComponentModel;
using OneUI.GeneratorSupport;
using OneUI.HotReload;

namespace OneUI.Components;

public abstract partial class Component
{
    /// <summary>Lists the template's expressions, handlers and child components by their text, so a changed template can be put together from them. Written by the markup compiler in development builds only.</summary>
    /// <param name="table">The table to fill.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    protected virtual void RegisterHotTable(HotTable table)
    {
    }

    /// <summary>Sets a state or parameter property by name from a boxed value, for a host that carries state across a restart. Written by the markup compiler in development builds only.</summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The value; it must be of the property's type.</param>
    /// <returns>Whether the component has that property and the value fit it.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public virtual bool TrySetState(string name, object? value) => false;

    internal void FillHotTable(HotTable table) => RegisterHotTable(table);

    internal void ClearSlots()
    {
        _slots = null;
        Forwarded = null;
    }

    /// <summary>Builds the component's nodes again from <paramref name="block"/>, in the nodes it already has where they fit.</summary>
    internal void HotRebuild(HotBlock block, HotChildren children)
    {
        if (!_mounted || _scope is null || _context?.Hot is not { } hot)
        {
            throw new InvalidOperationException("The component is not mounted in a development build.");
        }

        Scope scope = _scope;
        int parent = scope.ParentNode;
        var top = new List<int>();
        scope.CollectNodes(top);
        int endAnchor = 0;
        int last = -1;
        HotState.Node? holder = hot.Find(parent);
        if (holder is not null)
        {
            foreach (int id in top)
            {
                int at = holder.Kids.IndexOf(id);
                if (at > last)
                {
                    last = at;
                }
            }

            endAnchor = last >= 0 && last + 1 < holder.Kids.Count ? holder.Kids[last + 1] : 0;
        }

        children.Offer(_children);
        _context.Batch(() =>
        {
            scope.ResetForRebuild();
            var session = new ReuseSession(_context, hot, parent, top, endAnchor);
            hot.Session = session;
            try
            {
                block(scope, parent, endAnchor, []);
                session.Finish();
            }
            finally
            {
                hot.Session = null;
            }
        });
    }
}
