using System.Globalization;
using OneUI.Components;
using OneUI.GeneratorSupport;

namespace OneUI.HotReload;

/// <summary>What <see cref="TemplateReload.Apply"/> did.</summary>
public enum TemplateReloadStatus
{
    /// <summary>The component's nodes were rebuilt from the new template, in place; its state was kept.</summary>
    Applied,

    /// <summary>The template needs something the running build does not have (a new member, a changed expression, a component the build did not use). Nothing changed; restart the app to build it. <see cref="TemplateReloadResult.Causes"/> names what is missing.</summary>
    NeedsRebuild,

    /// <summary>The template has errors, listed in <see cref="TemplateReloadResult.Diagnostics"/> with the ids, texts and positions the markup compiler reports. Nothing changed.</summary>
    Rejected,

    /// <summary>This build cannot reload templates: it was not built for it, or the component is not mounted. See <see cref="TemplateReloadResult.Message"/>.</summary>
    Unavailable,
}

/// <summary>A problem in a template, as the markup compiler reports it.</summary>
/// <param name="Id">The diagnostic id (<c>OUI0010</c>).</param>
/// <param name="Message">The message, naming the fix.</param>
/// <param name="File">The template file.</param>
/// <param name="Line">The 1-based line where it starts.</param>
/// <param name="Column">The 1-based column where it starts.</param>
/// <param name="EndLine">The 1-based line where it ends.</param>
/// <param name="EndColumn">The 1-based column just past its end.</param>
public sealed record TemplateDiagnostic(string Id, string Message, string File, int Line, int Column, int EndLine, int EndColumn);

/// <summary>The outcome of re-applying a template.</summary>
public sealed class TemplateReloadResult
{
    internal TemplateReloadResult(TemplateReloadStatus status, string? message = null, IReadOnlyList<TemplateDiagnostic>? diagnostics = null, IReadOnlyList<string>? causes = null)
    {
        Status = status;
        Message = message ?? status.ToString();
        Diagnostics = diagnostics ?? [];
        Causes = causes ?? [];
    }

    /// <summary>What happened.</summary>
    public TemplateReloadStatus Status { get; }

    /// <summary>A one-line summary.</summary>
    public string Message { get; }

    /// <summary>For <see cref="TemplateReloadStatus.Rejected"/>: the compiler's diagnostics.</summary>
    public IReadOnlyList<TemplateDiagnostic> Diagnostics { get; }

    /// <summary>For <see cref="TemplateReloadStatus.NeedsRebuild"/>: what the template asks for that the running build lacks, each with its line.</summary>
    public IReadOnlyList<string> Causes { get; }
}

/// <summary>
/// Re-applies a changed template to a mounted component in a development build, keeping its state. The markup compiler writes into a
/// development build a table of each template expression, handler and child component by its text; the new template is read with the
/// compiler's own parser and checks, put together from the entries it still uses, and the component's nodes are rebuilt in place. Nodes
/// of the same kind are reused in document order, so focus, typed text and scroll position stay where the element survives; child
/// components of a kept tag keep their state.
/// </summary>
/// <remarks>
/// Development builds only: the <c>OneUIHotReload</c> MSBuild property (true when <c>Configuration</c> is <c>Debug</c>) turns on both the
/// tables and the code that reads them. With it false nothing of this is generated, and the trimmer and NativeAOT remove the code.
/// A child component's own children are created again when the child is rebuilt with its parent. Call on the UI thread.
/// </remarks>
public static class TemplateReload
{
    /// <summary>Whether this app was built for template reload.</summary>
    public static bool IsAvailable => HotSwitch.IsEnabled;

    /// <summary>Rebuilds a mounted component from a new template text.</summary>
    /// <param name="component">A mounted component whose class has a markup template.</param>
    /// <param name="template">The new content of the component's <c>.html</c> file.</param>
    /// <param name="sourcePath">The file path to report in diagnostics and source locations; defaults to the path the build read the template from.</param>
    /// <returns>What happened; nothing changes unless the status is <see cref="TemplateReloadStatus.Applied"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="component"/> or <paramref name="template"/> is null.</exception>
    public static TemplateReloadResult Apply(Component component, string template, string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(template);
        if (!HotSwitch.IsEnabled)
        {
            return new TemplateReloadResult(TemplateReloadStatus.Unavailable, "This build was not made for template reload (the OneUIHotReload property is false).");
        }

        if (!component.IsMounted)
        {
            return new TemplateReloadResult(TemplateReloadStatus.Unavailable, "The component is not mounted.");
        }

        var table = new HotTable();
        component.FillHotTable(table);
        if (table.IsEmpty)
        {
            return new TemplateReloadResult(TemplateReloadStatus.Unavailable, component.ComponentName + " has no template table: it is hand-written, or its markup did not compile into one.");
        }

        string file = sourcePath ?? table.SourceFile ?? component.ComponentName + ".html";
        var children = new HotChildren();
        var interpreter = new TemplateInterpreter(table, component, children, template, file);
        HotBlock? block = interpreter.Compile();
        var diagnostics = new List<TemplateDiagnostic>();
        var causes = new List<string>();
        foreach (Problem p in interpreter.Problems)
        {
            (int line, int col) = interpreter.Lines.Locate(p.Start);
            (int endLine, int endCol) = interpreter.Lines.Locate(Math.Max(p.End, p.Start + 1));
            if (p.Descriptor is { } d)
            {
                string message = string.Format(CultureInfo.InvariantCulture, d.MessageFormat, p.Args);
                diagnostics.Add(new TemplateDiagnostic(d.Id, message, file, line, col, endLine, endCol));
            }
            else
            {
                causes.Add($"{file}({line},{col}): needs {p.Needs}");
            }
        }

        if (diagnostics.Count > 0)
        {
            return new TemplateReloadResult(TemplateReloadStatus.Rejected, diagnostics[0].Id + ": " + diagnostics[0].Message, diagnostics, causes);
        }

        if (causes.Count > 0 || block is null)
        {
            return new TemplateReloadResult(TemplateReloadStatus.NeedsRebuild, "The template needs a rebuild: " + (causes.Count > 0 ? causes[0] : "unknown"), null, causes);
        }

        try
        {
            component.HotRebuild(block, children);
        }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidCastException or ChangeSetException or ArgumentException)
        {
            return new TemplateReloadResult(TemplateReloadStatus.Unavailable, "The rebuild failed and the view may be out of step; restart the app. " + ex.Message);
        }

        return new TemplateReloadResult(TemplateReloadStatus.Applied, "Template applied in place.");
    }
}
