using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>The iframe element in templates: its attributes build and bind, fixed values are checked, and what is still not an element stays OUI0013.</summary>
public class IframeTests
{
    private const string Body =
        "public partial class Comp { [State] public partial string Url { get; set; } [State] public partial string Doc { get; set; } public ElementRef Frame { get; } = new(); void Go() { } }";

    [Fact]
    public void AnIframeWithEveryAttributeBindsAndBuilds()
    {
        Gen.Result r = Gen.Run(Body,
            "<div><iframe ref=\"{Frame}\" src=\"{Url}\" srcdoc=\"{Doc}\" name=\"f\" sandbox=\"allow-scripts allow-same-origin\" allow=\"fullscreen\" allowfullscreen " +
            "loading=\"lazy\" referrerpolicy=\"no-referrer\" width=\"100%\" height=\"{Url}\" title=\"t\" class=\"c\" style=\"border:0\" on:load=\"Go\"></iframe></div>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Theory]
    [InlineData("<iframe loading=\"later\"></iframe>", "loading=\"later\"")]
    [InlineData("<iframe referrerpolicy=\"never\"></iframe>", "referrerpolicy=\"never\"")]
    [InlineData("<iframe sandbox=\"allow-scripts allow-everything\"></iframe>", "sandbox=")]
    [InlineData("<iframe width=\"wide\"></iframe>", "width=\"wide\"")]
    [InlineData("<div><iframe height=\"1.5\"></iframe></div>", "height=\"1.5\"")]
    public void ABadFixedValueIsOUI0090(string html, string at)
    {
        Gen.Result r = Gen.Run(Body, html);
        Microsoft.CodeAnalysis.Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == "OUI0090");
        Assert.Contains("iframe", d.GetMessage(), StringComparison.Ordinal);
        Assert.Equal(html.IndexOf(at, StringComparison.Ordinal), d.Location.SourceSpan.Start);
        Assert.Empty(r.CompileErrors);
    }

    [Theory]
    [InlineData("<iframe scr=\"a\"></iframe>")]
    [InlineData("<iframe href=\"a\"></iframe>")]
    public void AnAttributeIframeDoesNotHaveIsOUI0011(string html) =>
        Assert.Contains(Gen.Run(Body, html).Diagnostics, x => x.Id == "OUI0011");

    [Theory]
    [InlineData("<script></script>", "<script")]
    [InlineData("<style></style>", "<style")]
    [InlineData("<object data=\"a\"></object>", "<object")]
    [InlineData("<embed src=\"a\" />", "<embed")]
    public void WhatIsStillNotAllowedStaysOUI0013(string html, string at)
    {
        Gen.Result r = Gen.Run(Body, html);
        Microsoft.CodeAnalysis.Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == "OUI0013");
        Assert.Equal(html.IndexOf(at, StringComparison.Ordinal), d.Location.SourceSpan.Start);
    }
}
