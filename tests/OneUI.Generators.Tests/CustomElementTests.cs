using Microsoft.CodeAnalysis;
using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>Custom elements in templates: valid and invalid names, and the checks a typed script-element proxy adds.</summary>
public class CustomElementTests
{
    // The attributes are matched by metadata name only, so a library with that namespace stands in for the package that defines them.
    private static readonly MetadataReference Attributes = Gen.Library("RecursiveAI.OneWebRuntime.Proxies",
        "[System.AttributeUsage(System.AttributeTargets.Class)] public sealed class JsElementAttribute(string tagName) : System.Attribute { public string TagName { get; } = tagName; }\n" +
        "[System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Event)] public sealed class JsNameAttribute(string name) : System.Attribute { public string Name { get; } = name; }\n" +
        "[System.AttributeUsage(System.AttributeTargets.Class, AllowMultiple = true)] public sealed class JsSlotAttribute(string name) : System.Attribute { public string Name { get; } = name; }");

    private const string Component =
        "public partial class Comp { [State] public partial int Count { get; set; } [State] public partial string Name { get; set; } " +
        "public ElementRef<PlayerProxy> Player { get; } = new(); public ElementRef Plain { get; } = new(); " +
        "public void Inc() { } public void OnTime(PlayerArgs a) { } public void Bad(string s) { } }";

    private const string Proxy = """
        public sealed class PlayerArgs : System.EventArgs { public double Seconds { get; init; } }
        public enum Mode { Loop, Once }
        [RecursiveAI.OneWebRuntime.Proxies.JsElement("x-player")]
        [RecursiveAI.OneWebRuntime.Proxies.JsSlot("header")]
        [RecursiveAI.OneWebRuntime.Proxies.JsSlot("footer")]
        public class PlayerProxy
        {
            public string? Src { get; set; }
            public int MaxItems { get; set; }
            public bool Muted { get; set; }
            public int? Volume { get; set; }
            public Mode Mode { get; set; }
            public string URLValue { get; set; } = "";
            public object? Data { get; set; }
            public string ReadOnly { get; } = "";
            public event System.Action<PlayerArgs>? TimeChanged;
            public event System.EventHandler<PlayerArgs>? Ended;
            public event System.Action? Ready;
            public event System.Func<int>? Asked;
            [RecursiveAI.OneWebRuntime.Proxies.JsName("activeTab")] public string? Current { get; set; }
            [RecursiveAI.OneWebRuntime.Proxies.JsName("fooBAR")] public int Weird { get; set; }
            [RecursiveAI.OneWebRuntime.Proxies.JsName("seek-done")] public event System.Action<PlayerArgs>? Sought;
            [RecursiveAI.OneWebRuntime.Proxies.JsName("time-changed")] public event System.Action<PlayerArgs>? Moved;
        }
        """;

    private static Gen.Result Run(string html, string cs = Component) =>
        Gen.Run(cs, html, extraCs: Proxy, references: [Attributes]);

    /// <summary>The diagnostic is reported once, at the given text of the template, with no follow-on compiler errors.</summary>
    internal static void ExpectAt(string id, string html, string at)
    {
        Gen.Result r = Run(html);
        Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == id);
        Assert.EndsWith(".html", d.Location.GetLineSpan().Path, StringComparison.Ordinal);
        Assert.Equal(html.IndexOf(at, StringComparison.Ordinal), d.Location.SourceSpan.Start);
        Assert.Empty(r.CompileErrors);
    }

    private static void Fails(Gen.Result r, string id)
    {
        Assert.Contains(r.Diagnostics, d => d.Id == id);
        Assert.Empty(r.CompileErrors);
    }

    [Theory]
    [InlineData("x-foo")]
    [InlineData("my-element")]
    [InlineData("a-b-c")]
    [InlineData("x-1.2_3")]
    [InlineData("annotation-xml-2")]
    [InlineData("x-élan")]
    public void AValidCustomElementNameIsAccepted(string tag)
    {
        Gen.Result r = Run("<" + tag + ">hi</" + tag + ">");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".Element(\"" + tag + "\")", r.Source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("x-Foo", "lower-case")]
    [InlineData("font-face", "reserved")]
    [InlineData("font-face-src", "reserved")]
    [InlineData("annotation-xml", "reserved")]
    [InlineData("missing-glyph", "reserved")]
    [InlineData("color-profile", "reserved")]
    [InlineData("x-a:b", "not allowed")]
    public void AnInvalidCustomElementNameIsAnError(string tag, string why)
    {
        Gen.Result r = Run("<" + tag + ">hi</" + tag + ">");
        Fails(r, "OUI0080");
        Assert.Contains(why, r.Diagnostics.Single(d => d.Id == "OUI0080").GetMessage(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<p>a</p><x-Foo>x</x-Foo>", "<x-Foo>")]
    [InlineData("<p>a</p>\n<font-face>x</font-face>", "<font-face>")]
    [InlineData("<div><missing-glyph /></div>", "<missing-glyph")]
    [InlineData("<p>a</p><x-a:b>x</x-a:b>", "<x-a:b>")]
    [InlineData("<p>a</p><é-x>x</é-x>", "<é-x>")]
    public void AnInvalidCustomElementNameIsReportedAtTheElementsOpeningBracket(string html, string at)
    {
        ExpectAt("OUI0080", html, at);
        Gen.Result r = Run(html);
        Diagnostic d = r.Diagnostics.Single(x => x.Id == "OUI0080");
        Assert.Equal(html.IndexOf(at, StringComparison.Ordinal) + 1 + at.TrimStart('<').TrimEnd('>', ' ', '/').Length, d.Location.SourceSpan.End);
    }

    [Fact]
    public void AnUnknownElementIsStillReportedAtTheOpeningBracket() => ExpectAt("OUI0010", "<p>a</p><blink>x</blink>", "<blink");

    [Fact]
    public void AnUnknownNameWithoutAHyphenStaysUnknown()
    {
        Fails(Run("<foo>hi</foo>"), "OUI0010");
        Fails(Run("<Foo-bar>hi</Foo-bar>"), "OUI0010");
    }

    [Fact]
    public void WithoutAProxyAttributesAreStringsAndAnyEventIsAccepted()
    {
        Gen.Result r = Run("<x-foo label=\"a\" data-n=\"{Count}\" Some-Thing=\"{Name} !\" flag on:value-changed=\"Inc\" on:anything=\"{Count++}\" on:click=\"Inc\" class:on=\"{Count > 1}\">x</x-foo>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".Attr(__e1, \"label\", \"a\");", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"some-thing\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"flag\", \"\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("Listen<global::OneUI.Components.DomEvent>(__e1, \"value-changed\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("Listen<global::OneUI.Components.DomEvent>(__e1, \"anything\"", r.Source, StringComparison.Ordinal);
        Assert.DoesNotContain(".Prop(", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ARefOnAnUntypedCustomElementIsAPlainElementRef()
    {
        Gen.Result r = Run("<x-foo ref=\"{Plain}\"></x-foo>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".Ref((Plain), __e1);", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ChildrenGoIntoTheLightDomInOrderWithTheirSlotAttribute()
    {
        Gen.Result r = Run("<x-card><span slot=\"title\">T</span>text<b>bold</b><x-icon slot=\"end\"></x-icon></x-card>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        int span = r.Source.IndexOf("Element(\"span\")", StringComparison.Ordinal);
        int bold = r.Source.IndexOf("Element(\"b\")", StringComparison.Ordinal);
        int icon = r.Source.IndexOf("Element(\"x-icon\")", StringComparison.Ordinal);
        Assert.True(span > 0 && span < bold && bold < icon);
        Assert.Contains("\"slot\", \"title\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"slot\", \"end\"", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ProxyPropertiesGoOutAsPropertySetsAndGlobalAttributesStayAttributes()
    {
        Gen.Result r = Run("<x-player src=\"{Name}\" max-items=\"5\" muted volume=\"{Count}\" mode=\"Once\" url-value=\"u-{Name}\" id=\"p\" class=\"big\" data-x=\"1\" aria-label=\"{Name}\" title=\"t\"></x-player>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".Prop(__e1, \"src\", ", r.Source, StringComparison.Ordinal);
        Assert.Contains("Fmt.N<string?>((Name))", r.Source, StringComparison.Ordinal);
        Assert.Contains(".Prop(__e1, \"maxItems\", global::OneUI.Components.PropertyKind.Number, 0, () => global::OneUI.GeneratorSupport.Fmt.N<int>(5));", r.Source, StringComparison.Ordinal);
        Assert.Contains(".Prop(__e1, \"muted\", global::OneUI.Components.PropertyKind.Boolean, 0, () => global::OneUI.GeneratorSupport.Fmt.N<bool>(true));", r.Source, StringComparison.Ordinal);
        Assert.Contains(".Prop(__e1, \"volume\", ", r.Source, StringComparison.Ordinal);
        Assert.Contains("Fmt.N<global::System.Nullable<int>>((Count))", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"mode\", global::OneUI.Components.PropertyKind.Text, 0, () => global::OneUI.GeneratorSupport.Fmt.N<global::App.Mode>(global::App.Mode.Once)", r.Source, StringComparison.Ordinal);
        Assert.Contains(".Prop(__e1, \"urlValue\", ", r.Source, StringComparison.Ordinal);
        foreach (string plain in new[] { "\"id\", \"p\"", "\"class\", \"big\"", "\"data-x\", \"1\"", "\"title\", \"t\"" })
        {
            Assert.Contains(".Attr(__e1, " + plain + ")", r.Source, StringComparison.Ordinal);
        }

        Assert.Contains(".Attr(__e1, \"aria-label\", ", r.Source, StringComparison.Ordinal);
        Assert.DoesNotContain(".Attr(__e1, \"src\"", r.Source, StringComparison.Ordinal);
        Assert.DoesNotContain(".Attr(__e1, \"muted\"", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownOrReadOnlyProxyPropertyIsAnError()
    {
        Gen.Result r = Run("<x-player nope=\"1\"></x-player>");
        Fails(r, "OUI0081");
        Assert.Contains("max-items".Replace("-", ""), r.Diagnostics.Single(d => d.Id == "OUI0081").GetMessage().ToLowerInvariant(), StringComparison.Ordinal);
        Fails(Run("<x-player read-only=\"1\"></x-player>"), "OUI0081");
    }

    [Fact]
    public void AProxyPropertyIsTypeChecked()
    {
        Gen.Result r = Run("<x-player max-items=\"{Name}\"></x-player>");
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0032" && d.GetMessage().Contains("cannot convert", StringComparison.Ordinal));
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void AProxyPropertyValueThatCannotBeWrittenOrCarriedIsAnError()
    {
        Fails(Run("<x-player max-items=\"many\"></x-player>"), "OUI0083");
        Fails(Run("<x-player muted=\"maybe\"></x-player>"), "OUI0083");
        Fails(Run("<x-player mode=\"Never\"></x-player>"), "OUI0083");
        Fails(Run("<x-player data=\"{Name}\"></x-player>"), "OUI0083");
        Fails(Run("<x-player max-items=\"{Count}px\"></x-player>"), "OUI0083");
    }

    [Fact]
    public void AProxyEventIsSubscribedWithTheTypeTheEventDeclares()
    {
        Gen.Result r = Run("<x-player on:time-changed=\"OnTime\" on:ended=\"{Count = (int)e.Seconds}\" on:ready=\"Inc\" on:click=\"Inc\"></x-player>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".WithProxy<global::App.PlayerProxy>(__e1, \"x-player\", ", r.Source, StringComparison.Ordinal);
        Assert.Contains("global::System.Action<global::App.PlayerArgs> ", r.Source, StringComparison.Ordinal);
        Assert.Contains(" += ", r.Source, StringComparison.Ordinal);
        Assert.Contains(" -= ", r.Source, StringComparison.Ordinal);
        Assert.Contains("(__a0, e) =>", r.Source, StringComparison.Ordinal);
        Assert.Contains("OnTime(e)", r.Source, StringComparison.Ordinal);
        // A standard DOM event is still a DOM listener.
        Assert.Contains("Listen<global::OneUI.Components.MouseEvent>(__e1, \"click\"", r.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("\"time-changed\"", r.Source.Replace("on:time-changed", ""), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownProxyEventOrAWrongHandlerIsAnError()
    {
        Fails(Run("<x-player on:finished=\"Inc\"></x-player>"), "OUI0082");
        Fails(Run("<x-player on:asked=\"Inc\"></x-player>"), "OUI0082");
        Fails(Run("<x-player on:time-changed=\"Bad\"></x-player>"), "OUI0022");
        Fails(Run("<x-player on:time-changed=\"Missing\"></x-player>"), "OUI0021");
    }

    [Fact]
    public void ARefToATypedElementIsTheProxyRef()
    {
        Gen.Result r = Run("<x-player ref=\"{Player}\"></x-player>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".Ref<global::App.PlayerProxy>((Player), __e1, \"x-player\");", r.Source, StringComparison.Ordinal);
        Gen.Result wrong = Run("<x-player ref=\"{Plain}\"></x-player>");
        Assert.Contains(wrong.Diagnostics, d => d.Id == "OUI0032");
    }

    [Fact]
    public void AnUnknownSlotOfAProxyIsAWarningAndTheCodeIsStillGenerated()
    {
        Gen.Result r = Run("<x-player><span slot=\"header\">h</span><span slot=\"nope\">n</span><b>d</b></x-player>");
        Diagnostic d = Assert.Single(r.Diagnostics);
        Assert.Equal("OUI0084", d.Id);
        Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
        Assert.Empty(r.CompileErrors);
        Assert.Contains("Element(\"x-player\")", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"slot\", \"nope\"", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ProxiesInAReferencedLibraryAreFound()
    {
        MetadataReference lib = Gen.Library("RecursiveAI.OneWebRuntime.Proxies",
            "[System.AttributeUsage(System.AttributeTargets.Class)] public sealed class JsElementAttribute(string tagName) : System.Attribute { public string TagName { get; } = tagName; }\n" +
            "[JsElement(\"x-lib\")] public class LibProxy { public int Size { get; set; } }");
        Gen.Result r = Gen.Run(Component, "<x-lib size=\"3\"></x-lib><x-lib nope=\"3\"></x-lib>", references: [lib]);
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0081");
        Gen.Result ok = Gen.Run(Component, "<x-lib size=\"3\"></x-lib>", references: [lib]);
        Assert.Empty(ok.Diagnostics);
        Assert.Contains(".Prop(__e1, \"size\", global::OneUI.Components.PropertyKind.Number, 0, () => global::OneUI.GeneratorSupport.Fmt.N<int>(3));", ok.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ACustomElementInsideSvgIsStillNotAllowed()
    {
        Assert.Contains(Run("<svg><x-foo></x-foo></svg>").Diagnostics, d => d.Id == "OUI0013");
    }

    [Fact]
    public void AJsNameStatesThePropertyNameAndTheKindFollowsTheType()
    {
        Gen.Result r = Run("<x-player current=\"{Name}\" weird=\"{Count}\" muted=\"{Count > 1}\" src=\"a\" max-items=\"2\" mode=\"Once\" url-value=\"u\"></x-player>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".Prop(__e1, \"activeTab\", global::OneUI.Components.PropertyKind.Text", r.Source, StringComparison.Ordinal);
        Assert.Contains(".Prop(__e1, \"fooBAR\", global::OneUI.Components.PropertyKind.Number", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"muted\", global::OneUI.Components.PropertyKind.Boolean", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"maxItems\", global::OneUI.Components.PropertyKind.Number", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"mode\", global::OneUI.Components.PropertyKind.Text", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"urlValue\", global::OneUI.Components.PropertyKind.Text", r.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("\"current\"", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAttributeFindsAPropertyByItsJsName()
    {
        Gen.Result r = Run("<x-player active-tab=\"{Name}\"></x-player>");
        Assert.Empty(r.Diagnostics);
        Assert.Contains("\"activeTab\"", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEventIsFoundByItsJsNameFirstAndTheLooseMatchOnlyWithoutOne()
    {
        // 'time-changed' is the JsName of Moved; TimeChanged would also match loosely, but only events without a JsName do.
        Gen.Result r = Run("<x-player on:time-changed=\"OnTime\" on:seek-done=\"OnTime\" on:ended=\"OnTime\"></x-player>");
        Assert.Empty(r.Diagnostics.Where(d => d.Id == "OUI0082"));
        Assert.Empty(r.CompileErrors);
        Assert.Contains("Moved +=", r.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("TimeChanged +=", r.Source, StringComparison.Ordinal);
        Assert.Contains("Sought +=", r.Source, StringComparison.Ordinal);
        // Sought has a JsName, so its C# name no longer matches.
        Fails(Run("<x-player on:sought=\"OnTime\"></x-player>"), "OUI0082");
    }
}
