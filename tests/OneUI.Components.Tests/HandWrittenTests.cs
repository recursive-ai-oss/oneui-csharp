namespace OneUI.Components.Tests;

/// <summary>Components written without markup use the same calls the generated code does.</summary>
public class HandWrittenTests
{
    private sealed class Clicker : Component
    {
        private int _taps;

        public int Taps
        {
            get => _taps;
            set => SetState(ref _taps, value, 0);
        }

        protected override void Build(Scope scope, int parent, int before)
        {
            int button = scope.Element("button");
            scope.Attr(button, "id", "tap");
            scope.Listen<MouseEvent>(button, "click", _ => Taps++);
            int label = scope.Text(1UL << 0, () => $"{Taps} taps");
            scope.Insert(button, label);
            scope.ClassIf(button, "hot", 1UL << 0, () => Taps > 1);
            scope.Insert(parent, button, before);
        }
    }

    [Fact]
    public void AHandWrittenComponentUpdatesLikeAGeneratedOne()
    {
        var h = new Harness();
        h.Mount(new Clicker());
        h.Dom.ClearCommits();
        h.Dom.Click("#tap");
        Assert.Equal("text #3 '1 taps'", h.Last());
        h.Dom.Click("#tap");
        Assert.Equal("text #3 '2 taps'\n+class #2 hot", h.Last());
    }

    [Fact]
    public void TheReferenceDocumentRejectsAChangeThatNamesAMissingNode()
    {
        var dom = new Reference.ReferenceDocument();
        var ctx = new UiContext(dom);
        var ex = Assert.Throws<ChangeSetException>(() => ctx.SetText(99, "x"));
        Assert.Contains("99", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SelectorsCoverTheCommonCases()
    {
        var h = new Harness();
        h.Mount(new Samples.TodoList());
        ((Samples.TodoList)h.Context.Roots[0]).Set(new Samples.Todo(1, "A", true), new Samples.Todo(2, "B"));
        Assert.Equal(2, h.Dom.QueryAll("ul > li").Count);
        Assert.Single(h.Dom.QueryAll("li.done"));
        Assert.Single(h.Dom.QueryAll("li:not(.done)"));
        Assert.Equal("1: B", h.Dom.Text("li:nth-child(2)"));
        Assert.Equal("0: A", h.Dom.Text("li:first-child"));
        Assert.Single(h.Dom.QueryAll("li[data-id=\"2\"] , h1.nothing"));
        Assert.Equal("2 items", h.Dom.Text("ul + p"));
        Assert.Throws<Reference.SelectorSyntaxException>(() => h.Dom.Query("li:hover-nope"));
    }

    private sealed class Ticked : Component
    {
        protected override void Build(Scope scope, int parent, int before)
        {
            int box = scope.Element("input");
            scope.Attr(box, "type", "checkbox");
            scope.Attr(box, "checked", "");
            scope.Insert(parent, box, before);
        }
    }

    [Fact]
    public void CheckedMatchesACheckboxWhoseCheckedAttributeSetsItsDefault()
    {
        var h = new Harness();
        h.Mount(new Ticked());
        Assert.Single(h.Dom.QueryAll("input:checked"));
    }

    private static Harness Todos()
    {
        var h = new Harness();
        h.Mount(new Samples.TodoList());
        ((Samples.TodoList)h.Context.Roots[0]).Set(new Samples.Todo(1, "A", true), new Samples.Todo(2, "B"));
        return h;
    }

    [Theory]
    [InlineData("[data-id=1]")]
    [InlineData("[data-id!=1]")]
    [InlineData("[data-id=]")]
    [InlineData("[=1]")]
    [InlineData("[data-id=a b]")]
    public void AnAttributeSelectorThatBreaksSelectors4Section6Point1IsASyntaxError(string selector)
    {
        Harness h = Todos();
        Assert.Throws<Reference.SelectorSyntaxException>(() => h.Dom.QueryAll(selector));
    }

    [Theory]
    [InlineData("[data-id")]
    [InlineData("[data-id=\"1\"")]
    [InlineData("[ data-id ]")]
    public void AnAttributeBlockOpenAtTheEndOfTheInputIsClosedThere(string selector)
    {
        Harness h = Todos();
        Assert.NotEmpty(h.Dom.QueryAll(selector));
    }

    [Fact]
    public void AttributeValuesMayBeIdentifiersAndTakeTheCaseFlag()
    {
        Harness h = Todos();
        Assert.Equal(2, h.Dom.QueryAll("li[data-id]").Count);
        Assert.Empty(h.Dom.QueryAll("li[data-id=x]"));
        Assert.Single(h.Dom.QueryAll("li[data-id=\"2\" i]"));
    }

    [Theory]
    [InlineData("li::before")]
    [InlineData("li:after")]
    [InlineData("ul > li::marker")]
    public void APseudoElementIsAValidSelectorThatMatchesNoElement(string selector)
    {
        Harness h = Todos();
        Assert.Empty(h.Dom.QueryAll(selector));
    }

    [Theory]
    [InlineData("li:not(.done", 1)]
    [InlineData("li:nth-child(2n", 1)]
    [InlineData("li:nth-child(1", 1)]
    public void AFunctionOpenAtTheEndOfTheInputIsClosedThere(string selector, int expected)
    {
        Harness h = Todos();
        Assert.Equal(expected, h.Dom.QueryAll(selector).Count);
    }

    [Fact]
    public void AFunctionWithNothingInsideIsStillASyntaxError()
    {
        Harness h = Todos();
        Assert.Throws<Reference.SelectorSyntaxException>(() => h.Dom.QueryAll("li:not("));
    }
}
