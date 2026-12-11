using Microsoft.CodeAnalysis;
using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>A component marks one element <c>forward-attrs</c>; the attributes, classes, styles and events its tag carries beyond its parameters go there, checked against that element.</summary>
public class ForwardTests
{
    private const string Body =
        "public partial class Comp { [State] public partial int Count { get; set; } [State] public partial string Name { get; set; } public void Inc() { } }";

    private const string Fwd = "public partial class Fwd { [Param] public partial string Title { get; set; } }";

    private static Gen.Result Run(string html, string target = "<button forward-attrs>{Title}</button>", Microsoft.CodeAnalysis.MetadataReference[]? references = null) =>
        Gen.Run(Body, html, extraCs: Fwd, references: references, more: [("Fwd", target)]);

    private static Diagnostic Expect(Gen.Result r, string id)
    {
        Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == id);
        Assert.Empty(r.CompileErrors);
        return d;
    }

    [Fact]
    public void ForwardedAttributesBuildAndGenerateTheExpectedCode()
    {
        Gen.Result r = Run("<Fwd Title=\"t\" id=\"go\" class=\"wide {Name}\" class:on=\"{Count > 0}\" style=\"margin-left: 4px\" style:opacity=\"{Name}\" data-k=\"{Count}\" aria-label=\"x\" disabled=\"{Count > 3}\" on:click=\"Inc\" on:keydown=\"{Count++}\" />");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".SetForward(new global::OneUI.GeneratorSupport.SlotContent(this,", r.Source, StringComparison.Ordinal);
        Assert.Contains(".ClassList(", r.Source, StringComparison.Ordinal);
        Assert.Contains(".StyleFixed(", r.Source, StringComparison.Ordinal);
        Assert.Equal(GoodInputTests.Golden("forward.g.cs.txt", r.Source).ReplaceLineEndings("\n"), r.Source.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void AFixedClassIsAddedWithoutReplacingTheTargetsClasses()
    {
        Gen.Result r = Run("<Fwd Title=\"t\" class=\"wide\" />");
        Assert.Empty(r.Diagnostics);
        Assert.Contains(".ClassTokens(", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTargetCallsForwardAfterItsOwnAttributes()
    {
        Gen.Result r = Run("<Fwd Title=\"t\" />", "<button class=\"b {Title}\" forward-attrs on:click=\"{Title.ToString()}\">x</button>");
        Assert.Empty(r.Diagnostics);
        int cls = r.Source.IndexOf(".ClassList(", StringComparison.Ordinal);
        int fwd = r.Source.IndexOf(".Forward(", StringComparison.Ordinal);
        Assert.True(cls > 0 && fwd > cls, "Forward must follow the element's own class binding");
        Assert.DoesNotContain("forward-attrs", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ACallerThatPassesNothingExtraGeneratesNoForwardingCode()
    {
        Gen.Result r = Run("<Fwd Title=\"t\" />");
        Assert.Empty(r.Diagnostics);
        Assert.DoesNotContain("SetForward", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ABoundFormControlIsForwarded()
    {
        Gen.Result r = Run("<Fwd Title=\"t\" bind:value=\"Name\" maxlength=\"5\" />", "<input forward-attrs />");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".BindValue(", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Oui0089AnAttributeTheTargetDoesNotHave()
    {
        Gen.Result r = Run("<Fwd Title=\"t\" href=\"/x\" />");
        Diagnostic d = Expect(r, "OUI0089");
        Assert.Contains("'href'", d.GetMessage(), StringComparison.Ordinal);
        Assert.Contains("<button>", d.GetMessage(), StringComparison.Ordinal);
        Assert.Contains("'Fwd'", d.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void ForwardedEventsAndDirectivesAreCheckedLikeOnTheElement()
    {
        Expect(Run("<Fwd Title=\"t\" on:nope=\"Inc\" />"), "OUI0020");
        Expect(Run("<Fwd Title=\"t\" on:click=\"Missing\" />"), "OUI0021");
        Expect(Run("<Fwd Title=\"t\" style=\"color: {Name}\" />"), "OUI0015");
        Expect(Run("<Fwd Title=\"t\" style:colour=\"red\" />"), "OUI0101");
        Expect(Run("<Fwd Title=\"t\" bind:value=\"Name\" />"), "OUI0040");
        Expect(Run("<Fwd Title=\"t\" data-k=\"{Missing}\" />"), "OUI0031");
        Expect(Run("<Fwd Title=\"t\" onclick=\"x\" />"), "OUI0014");
    }

    [Fact]
    public void AComponentWithoutATargetStillRejectsUndeclaredAttributes()
    {
        Gen.Result r = Run("<Fwd Title=\"t\" class=\"x\" />", "<button>{Title}</button>");
        Expect(r, "OUI0060");
    }

    [Fact]
    public void ADeclaredParameterIsNotForwarded()
    {
        Gen.Result r = Run("<Fwd Title=\"{Name}\" />");
        Assert.Empty(r.Diagnostics);
        Assert.DoesNotContain("SetForward", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Oui0088TheMarkerMustBeABareAttributeOnOneHtmlElement()
    {
        Gen.Result two = Gen.Run(Body, "<div forward-attrs></div><p forward-attrs></p>");
        Expect(two, "OUI0088");
        Expect(Gen.Run(Body, "<div forward-attrs=\"x\"></div>"), "OUI0088");
        Expect(Gen.Run(Body, "<svg><rect forward-attrs /></svg>"), "OUI0088");
        Assert.Contains(Gen.Run(Body, "<x-card forward-attrs></x-card>").Diagnostics, d => d.Id == "OUI0088");
        Expect(Run("<Fwd Title=\"t\" forward-attrs />"), "OUI0088");
    }

    private static readonly MetadataReference Lib = Gen.Library("LibF",
        "public partial class Pill { [Param] public partial string Title { get; set; } }", ("Pill", "<span class=\"pill\" forward-attrs>{Title}</span>", null));

    [Fact]
    public void AComponentFromAReferencedAssemblyForwardsToo()
    {
        Gen.Result ok = Gen.Run(Body, "<Pill Title=\"t\" class=\"x\" data-k=\"1\" on:click=\"Inc\" />", references: [Lib]);
        Assert.Empty(ok.Diagnostics);
        Assert.Empty(ok.CompileErrors);
        Assert.Contains(".SetForward(", ok.Source, StringComparison.Ordinal);
        Diagnostic d = Assert.Single(Gen.Run(Body, "<Pill Title=\"t\" href=\"x\" />", references: [Lib]).Diagnostics, x => x.Id == "OUI0089");
        Assert.Contains("<span>", d.GetMessage(), StringComparison.Ordinal);
    }
}
