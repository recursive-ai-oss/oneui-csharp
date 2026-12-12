using System.Collections.Generic;

namespace OneUI.Components.Tests.Samples;

/// <summary>A list item whose title counts how often a binding reads it.</summary>
public sealed class Tracked(int id, string title)
{
    private readonly string _title = title;

    public static int Reads { get; set; }

    public int Id { get; } = id;

    public string Title
    {
        get
        {
            Reads++;
            return _title;
        }
    }
}

public partial class TrackedList
{
    [State]
    public partial List<Tracked> Items { get; set; }

    public TrackedList() => Items = [];
}
