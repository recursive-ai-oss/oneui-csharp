using System.Collections.Generic;
using System.Linq;

namespace OneUI.Components.Tests.Samples;

public sealed record Todo(int Id, string Title, bool Done = false);

public partial class TodoList
{
    [State]
    public partial string Title { get; set; }

    [State]
    public partial List<Todo> Items { get; set; }

    public TodoList()
    {
        Title = "Todos";
        Items = [];
    }

    public void Set(params Todo[] items) => Items = [.. items];

    public void Add(Todo t) => Items = [.. Items, t];

    public void Remove(int id) => Items = [.. Items.Where(t => t.Id != id)];
}
