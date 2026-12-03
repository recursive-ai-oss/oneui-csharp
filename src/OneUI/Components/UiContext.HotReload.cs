using OneUI.HotReload;

namespace OneUI.Components;

/// <summary>Where an element was written in its template.</summary>
/// <param name="File">The template file as the build or the hot-reload caller named it.</param>
/// <param name="Line">The 1-based line of the element's opening tag.</param>
/// <param name="Column">The 1-based column of the opening tag's <c>&lt;</c>.</param>
public readonly record struct SourceLocation(string File, int Line, int Column);

public sealed partial class UiContext
{
    /// <summary>
    /// Where the template wrote an element, for tools that map a node back to its markup. Only development builds (those built with
    /// the <c>OneUIHotReload</c> MSBuild property, true in Debug) record it.
    /// </summary>
    /// <param name="node">The element id.</param>
    /// <param name="location">The file, line and column of its opening tag.</param>
    /// <returns>Whether the build recorded a location for the node.</returns>
    public bool TryGetSource(int node, out SourceLocation location)
    {
        location = default;
        return _hot is not null && _hot.Sources.TryGetValue(node, out location);
    }

    internal HotState? Hot => _hot;

    internal bool IsReusingNodes => _hot?.Session is not null;

    internal void RecordSource(int node, string file, int line, int column)
    {
        if (_hot is not null)
        {
            _hot.Sources[node] = new SourceLocation(file, line, column);
        }
    }

    /// <summary>Records a change without the reuse filter; used by the session itself for the changes it decides on.</summary>
    internal void RecordForSession(Change c)
    {
        _hot?.Observe(c);
        _pending.Add(c);
    }
}
