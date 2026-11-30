using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

/// <summary>Components declared in another assembly (tests/OneUI.TestLibrary) used from this project's templates.</summary>
public class LibraryTests
{
    [Fact]
    public void ComponentsFromAReferencedAssemblyRenderWithSlotsAndParameters()
    {
        var h = new Harness();
        UsesLibrary c = h.Mount(new UsesLibrary());
        Assert.Equal("Hello", h.Dom.Text("section h3"));
        Assert.Equal("inside Hello", h.Dom.Text("#body"));
        Assert.NotNull(h.Dom.Query("#foot svg path"));
        Assert.Equal("Hello", h.Dom.Text(".raw-badge"));
        Assert.Equal("20", h.Dom.Require("#foot svg").GetAttribute("width"));
        Assert.Equal("red", h.Dom.Require("#foot svg").GetAttribute("stroke"));

        c.Title = "Bye";
        c.Tint = "green";
        c.Raised = true;
        Assert.Equal("Bye", h.Dom.Text("section h3"));
        Assert.Equal("inside Bye", h.Dom.Text("#body"));
        Assert.Equal("Bye", h.Dom.Text(".raw-badge"));
        Assert.Equal("green", h.Dom.Require("#foot svg").GetAttribute("stroke"));
        Assert.Contains("raised", h.Dom.Require("section").Classes);
    }

    [Fact]
    public void ALibraryComponentsStylesheetTravelsWithIt()
    {
        var h = new Harness();
        h.Mount(new UsesLibrary());
        (string key, string css) = Assert.Single(h.Dom.StyleSheets, s => s.Css.Contains(".lib-card", StringComparison.Ordinal));
        Assert.StartsWith("data-oui-", key, StringComparison.Ordinal);
        Assert.Contains("padding", css, StringComparison.Ordinal);
        Assert.Contains("[" + key + "]", css, StringComparison.Ordinal);
        Assert.NotNull(h.Dom.Query("section[" + key + "]"));
        Assert.NotNull(h.Dom.Query("svg[" + Assert.Single(h.Dom.StyleSheets, s => s.Css.Contains(".lib-icon", StringComparison.Ordinal)).Key + "]"));
        Assert.Equal(2, h.Dom.StyleSheets.Count);
    }

    [Fact]
    public void SlotNamesAreCheckedAgainstTheLibraryAtBuildTime()
    {
        // The positive path is this project compiling UsesLibrary; the negative paths are in the generator tests.
        Assert.Contains(typeof(UsesLibrary).Assembly.GetReferencedAssemblies(), a => a.Name == "OneUI.TestLibrary");
    }
}
