using System.Text;
using OneUI.Components.Reference;

namespace OneUI.Components.Tests;

/// <summary>A context wired to a reference document, and a readable form of commits for exact assertions.</summary>
internal sealed class Harness
{
    public Harness()
    {
        Dom = new ReferenceDocument();
        Context = new UiContext(Dom);
        Dom.Context = Context;
    }

    public ReferenceDocument Dom { get; }

    public UiContext Context { get; }

    public T Mount<T>(T c)
        where T : Component
    {
        Context.Mount(c);
        return c;
    }

    /// <summary>The changes of the last commit, one per line.</summary>
    public string Last() => Describe(Dom.Commits[^1]);

    public static string Describe(ChangeSet set) => string.Join("\n", set.Changes.Select(Describe));

    public static string Describe(Change c) => c.Kind switch
    {
        ChangeKind.CreateElement => $"create <{c.Name}> #{c.Node}",
        ChangeKind.CreateText => $"create text #{c.Node} '{c.Value}'",
        ChangeKind.Insert => $"insert #{c.Other} into #{c.Node}" + (c.Before == 0 ? "" : $" before #{c.Before}"),
        ChangeKind.Move => $"move #{c.Other} into #{c.Node}" + (c.Before == 0 ? "" : $" before #{c.Before}"),
        ChangeKind.Remove => $"remove #{c.Node}",
        ChangeKind.SetAttribute => $"attr #{c.Node} {c.Name}='{c.Value}'",
        ChangeKind.RemoveAttribute => $"unattr #{c.Node} {c.Name}",
        ChangeKind.SetText => $"text #{c.Node} '{c.Value}'",
        ChangeKind.AddClass => $"+class #{c.Node} {c.Name}",
        ChangeKind.RemoveClass => $"-class #{c.Node} {c.Name}",
        ChangeKind.SetStyle => $"style #{c.Node} {c.Name}:{c.Value}",
        ChangeKind.RemoveStyle => $"unstyle #{c.Node} {c.Name}",
        ChangeKind.SetProperty => $"prop #{c.Node} {c.Name}='{c.Value}'",
        ChangeKind.AddListener => $"listen #{c.Node} {c.Name}",
        ChangeKind.RemoveListener => $"unlisten #{c.Node} {c.Name}",
        ChangeKind.AddStyleSheet => $"sheet {c.Name}",
        _ => c.Kind.ToString(),
    };

    public static int Count(ChangeSet set, ChangeKind kind) => set.Changes.Count(c => c.Kind == kind);

    /// <summary>Counts the changes of a kind whose element name or attribute name is <paramref name="name"/>; for <see cref="ChangeKind.SetText"/> any text change.</summary>
    public static int Count(ChangeSet set, ChangeKind kind, string name) =>
        set.Changes.Count(c => c.Kind == kind && (kind == ChangeKind.SetText || c.Name == name));
}
