using OneUI.Components;

namespace OneUI.TestLibrary;

/// <summary>A component written without markup: it builds its nodes with the same calls the generated code makes. It accepts any slot name.</summary>
public sealed class RawBadge : Component
{
    private string _text = "";

    /// <summary>The badge text.</summary>
    [Param]
    public string Text
    {
        get => _text;
        set => SetState(ref _text, value, 0);
    }

    /// <inheritdoc />
    protected override void Build(Scope scope, int parent, int before)
    {
        int span = scope.Element("span");
        scope.Attr(span, "class", "raw-badge");
        scope.Insert(span, scope.Text(1UL, () => _text), 0);
        scope.Insert(parent, span, before);
    }
}
