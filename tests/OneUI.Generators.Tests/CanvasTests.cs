using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>The canvas element in templates: sizes are checked when they are literals, and everything else about it builds.</summary>
public class CanvasTests
{
    private const string Body =
        "public partial class Comp { [State] public partial int W { get; set; } public ElementRef Surface { get; } = new(); void Draw() { } }";

    [Theory]
    [InlineData("<canvas width=\"abc\"></canvas>", "width=\"abc\"")]
    [InlineData("<canvas height=\"-3\"></canvas>", "height=\"-3\"")]
    [InlineData("<div><canvas width=\"1.5\"></canvas></div>", "width=\"1.5\"")]
    [InlineData("<canvas width=\"\"></canvas>", "width=\"\"")]
    public void ALiteralSizeThatIsNotAWholeNumberIsOUI0086(string html, string at)
    {
        Gen.Result r = Gen.Run(Body, html);
        Microsoft.CodeAnalysis.Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == "OUI0086");
        Assert.Contains("canvas", d.GetMessage(), StringComparison.Ordinal);
        Assert.Equal(html.IndexOf(at, StringComparison.Ordinal), d.Location.SourceSpan.Start);
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void SizesBoundRefsAndEventsOnACanvasBuild()
    {
        Gen.Result r = Gen.Run(Body,
            "<canvas ref=\"{Surface}\" width=\"{W}\" height=\"150\" class=\"c\" style=\"display:block\" tabindex=\"0\" on:click=\"Draw\" on:pointermove=\"Draw\">no canvas support</canvas>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void ASizeThatIsNotAnAttributeOfCanvasStaysUnknown()
    {
        Gen.Result r = Gen.Run(Body, "<canvas size=\"3\"></canvas>");
        Assert.Contains(r.Diagnostics, x => x.Id == "OUI0011");
    }
}
