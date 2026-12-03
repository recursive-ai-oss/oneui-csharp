using System.ComponentModel;

namespace OneUI.Components;

public sealed partial class Scope
{
    /// <summary>Records where an element was written in its template, for <see cref="UiContext.TryGetSource(int, out SourceLocation)"/>. Written by the markup compiler in development builds only.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="file">The template file.</param>
    /// <param name="line">The 1-based line.</param>
    /// <param name="column">The 1-based column.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void Source(int node, string file, int line, int column) => Context.RecordSource(node, file, line, column);

    /// <summary>Like <see cref="Listen{TEvent}(int, string, Action{TEvent})"/> for a handler that takes the event as it is; a payload of the wrong class for the type is dropped.</summary>
    internal void ListenRaw(int node, string type, Action<DomEvent> handler)
    {
        Type? payload = DomEvents.PayloadOf(type);
        Action<DomEvent> wrapped = e =>
        {
            if (payload is null || payload.IsInstanceOfType(e))
            {
                handler(e);
            }
            else
            {
                Context.Diagnostics?.Invoke($"'{type}' event on node {node} carries {e.GetType().Name}, expected {payload.Name}; dropped.");
            }
        };
        _listeners.Add((node, type, wrapped));
        Context.AddListener(node, type, wrapped);
    }

    /// <summary>
    /// Takes the scope apart without removing its nodes or ending its own component: child scopes and components are disposed, listeners
    /// are removed, bindings and cleanups end. The caller builds into the scope again and decides what happens to the old nodes.
    /// </summary>
    internal void ResetForRebuild()
    {
        foreach (Scope c in _children)
        {
            c.Dispose(false, false, true);
        }

        _children.Clear();
        foreach ((int node, string type, Action<DomEvent> handler) in _listeners)
        {
            Context.RemoveListener(node, type, handler, nodeRemoved: false);
        }

        _listeners.Clear();
        Action[] cleanups = [.. _cleanups];
        _cleanups.Clear();
        foreach (Action a in cleanups)
        {
            a();
        }

        _subs.Clear();
        _entries.Clear();
    }
}
