using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>Flow-relative (logical) longhands in component CSS: the engine resolves each to its physical partner, so they build.</summary>
public class LogicalPropertyTests
{
    private const string Html = "<div class=\"a\">x</div>";

    [Theory]
    [InlineData("border-start-start-radius", "6px")]
    [InlineData("border-start-end-radius", "6px")]
    [InlineData("border-end-start-radius", "0")]
    [InlineData("border-end-end-radius", "50%")]
    [InlineData("border-inline-start-width", "1px")]
    [InlineData("border-inline-end-style", "solid")]
    [InlineData("border-block-start-color", "red")]
    [InlineData("margin-inline-start", "auto")]
    [InlineData("margin-block-end", "4px")]
    [InlineData("padding-inline-end", "8px")]
    [InlineData("padding-block-start", "2px")]
    [InlineData("inset-inline-start", "0")]
    [InlineData("inline-size", "10em")]
    [InlineData("block-size", "50%")]
    [InlineData("min-inline-size", "0")]
    [InlineData("max-block-size", "none")]
    [InlineData("scroll-padding-inline-end", "4px")]
    [InlineData("overflow-inline", "auto")]
    [InlineData("contain-intrinsic-block-size", "auto 100px")]
    public void LogicalLonghandBuilds(string property, string value)
    {
        Gen.Result r = Gen.Run("public partial class Comp { }", Html, ".a { " + property + ": " + value + "; }");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void LogicalLonghandValueIsStillChecked()
    {
        Gen.Result r = Gen.Run("public partial class Comp { }", Html, ".a { border-start-start-radius: banana; }");
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0102");
    }

    [Fact]
    public void NameWithoutAnEngineCounterpartIsStillUnknown()
    {
        Gen.Result r = Gen.Run("public partial class Comp { }", Html, ".a { border-inline-start-radius-x: 1px; }");
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0101");
    }
}
