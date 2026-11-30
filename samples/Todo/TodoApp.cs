using OneUI.Components;

namespace TodoSample;

/// <summary>One thing to do.</summary>
public sealed record TodoItem(int Id, string Title, bool Done = false);

/// <summary>The sample app's root component: a heading, an input, and a keyed list of rows.</summary>
public partial class TodoApp
{
    private int _nextId = 1;

    [State]
    public partial string Heading { get; set; }

    [State]
    public partial string Draft { get; set; }

    [State]
    public partial List<TodoItem> Items { get; set; }

    public TodoApp()
    {
        Heading = "Todo";
        Draft = "";
        Items = [];
    }

    /// <summary>How many items are not done yet. Read from the template; it recomputes after any state change.</summary>
    public int Remaining => Items.Count(t => !t.Done);

    private void Add()
    {
        string title = Draft.Trim();
        if (title.Length == 0)
        {
            return;
        }

        Items = [.. Items, new TodoItem(_nextId++, title)];
        Draft = "";
    }

    private void OnKey(KeyboardEvent e)
    {
        if (e.Key == "Enter")
        {
            Add();
        }
    }

    private void Toggle(int id) => Items = [.. Items.Select(t => t.Id == id ? t with { Done = !t.Done } : t)];

    private void Remove(int id) => Items = [.. Items.Where(t => t.Id != id)];
}
