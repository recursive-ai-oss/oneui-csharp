using System.Runtime.CompilerServices;
using OneUI.Components.Reference;
using OneUI.HotReload;
using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class ForwardTests
{
    private static string Source(string name, [CallerFilePath] string path = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, "Samples", name));

    private static (Harness H, FwdPage P) Mounted()
    {
        var h = new Harness();
        var p = h.Mount(new FwdPage());
        return (h, p);
    }

    [Fact]
    public void ClassAndStyleMergeWithTheTargetsOwn()
    {
        (Harness h, FwdPage _) = Mounted();
        DomNode b = h.Dom.Require("#go");
        Assert.Equal("button", b.Tag);
        Assert.Equal(["btn", "primary", "wide", "calm"], b.Classes.Take(4).ToArray());
        Assert.Equal("4px", b.Style["margin-left"]);
        // The caller's declaration wins over the component's own binding of the same property.
        Assert.Equal("blue", b.Style["color"]);
        Assert.Equal("1", b.Style["opacity"]);
        Assert.Equal("Go", b.TextContent);
    }

    [Fact]
    public void ForwardedAttributesAreSetAndFollowState()
    {
        (Harness h, FwdPage p) = Mounted();
        DomNode b = h.Dom.Require("#go");
        Assert.Equal("1", b.GetAttribute("data-k"));
        Assert.Equal("Go now", b.GetAttribute("aria-label"));
        Assert.Equal("t", b.GetAttribute("title"));
        Assert.Null(b.GetAttribute("disabled"));

        p.Label = null;
        Assert.Null(b.GetAttribute("aria-label"));
        p.Label = "Again";
        Assert.Equal("Again", b.GetAttribute("aria-label"));
        p.Off = true;
        Assert.Equal("", b.GetAttribute("disabled"));
        p.Off = false;
        Assert.Null(b.GetAttribute("disabled"));
        p.Opacity = "0.5";
        Assert.Equal("0.5", b.Style["opacity"]);
    }

    [Fact]
    public void ABoundClassChangesOnlyItsOwnClasses()
    {
        (Harness h, FwdPage p) = Mounted();
        DomNode b = h.Dom.Require("#go");
        p.Tone = "loud";
        Assert.Contains("loud", b.Classes);
        Assert.DoesNotContain("calm", b.Classes);
        Assert.Contains("btn", b.Classes);
        Assert.Contains("wide", b.Classes);

        // The component's own bound class changes too, and the caller's classes stay.
        p.Kind = "secondary";
        Assert.Contains("secondary", b.Classes);
        Assert.DoesNotContain("primary", b.Classes);
        Assert.Contains("loud", b.Classes);
        Assert.Contains("wide", b.Classes);
    }

    [Fact]
    public void ForwardedEventsFireBesideTheComponentsOwn()
    {
        (Harness h, FwdPage p) = Mounted();
        FwdButton btn = p.Children.OfType<FwdButton>().Single();
        Assert.DoesNotContain("active", h.Dom.Require("#go").Classes);

        h.Dom.Click("#go");
        h.Dom.Click("#go");

        Assert.Equal(2, btn.Presses);
        Assert.Equal(2, p.Clicks);
        Assert.Contains("active", h.Dom.Require("#go").Classes);
        Assert.True(h.Dom.Require("#go").Listens("keydown"));
    }

    [Fact]
    public void TheComponentsOwnStyleBindingStopsWritingWhatTheCallerSet()
    {
        (Harness h, FwdPage p) = Mounted();
        FwdButton btn = p.Children.OfType<FwdButton>().Single();
        btn.Color = "green";
        Assert.Equal("blue", h.Dom.Require("#go").Style["color"]);
    }

    [Fact]
    public void ForwardingFollowsTheBlockThatHoldsTheComponent()
    {
        (Harness h, FwdPage p) = Mounted();
        p.Show = false;
        Assert.Null(h.Dom.Query("#go"));
        p.Tone = "x";
        p.Show = true;

        h.Dom.Click("#go");
        Assert.Equal(1, p.Clicks);
        Assert.Contains("x", h.Dom.Require("#go").Classes);
        Assert.Equal("blue", h.Dom.Require("#go").Style["color"]);
    }

    [Fact]
    public void AFormControlTakesAttributesEventsAndBindings()
    {
        (Harness h, FwdPage p) = Mounted();
        DomNode input = h.Dom.Require("#name");
        Assert.Equal("input", input.Tag);
        Assert.Equal("5", input.GetAttribute("maxlength"));
        Assert.Equal("Name", input.GetAttribute("placeholder"));
        Assert.Contains("field", input.Classes);

        h.Dom.Input("#name", "Ada");
        Assert.Equal("Ada", p.Text);
        p.Text = "Grace";
        Assert.Equal("Grace", input.GetProperty("value"));
        Assert.True(input.Listens("keydown"));
    }

    [Fact]
    public void NothingForwardedMeansNoExtraWork()
    {
        var h = new Harness();
        h.Mount(new FwdInput());
        // A component its parent passes nothing to creates no forwarding scope and records only its own nodes and classes.
        Assert.Equal("field", string.Join(' ', h.Dom.Require("input").Classes));
        Assert.Empty(h.Dom.Require("input").Style);
    }

    [Fact]
    public void EditingTheParentsTemplateReappliesWhatItForwards()
    {
        (Harness h, FwdPage p) = Mounted();
        string edited = Source("FwdPage.html").Replace("data-k=\"1\"", "data-k=\"2\" data-z=\"{Label}\" class:hot=\"{Clicks > 0}\"", StringComparison.Ordinal);

        TemplateReloadResult r = TemplateReload.Apply(p, edited);

        Assert.True(r.Status == TemplateReloadStatus.Applied, r.Message + " " + string.Join("; ", r.Diagnostics.Select(d => d.ToString())) + string.Join("; ", r.Causes));
        DomNode b = h.Dom.Require("#go");
        Assert.Equal("2", b.GetAttribute("data-k"));
        Assert.Equal("Go now", b.GetAttribute("data-z"));
        Assert.DoesNotContain("hot", b.Classes);
        h.Dom.Click("#go");
        h.Dom.Click("#go");
        p.Label = "Done";
        Assert.Equal("Done", h.Dom.Require("#go").GetAttribute("data-z"));
        Assert.Contains("hot", h.Dom.Require("#go").Classes);
        Assert.Contains("btn", h.Dom.Require("#go").Classes);
        Assert.Contains("wide", h.Dom.Require("#go").Classes);
        Assert.Equal(2, p.Clicks);
        Assert.Equal("4px", h.Dom.Require("#go").Style["margin-left"]);
    }

    [Fact]
    public void EditingTheChildsTemplateKeepsWhatTheParentPassed()
    {
        (Harness h, FwdPage p) = Mounted();
        FwdButton btn = p.Children.OfType<FwdButton>().Single();
        string edited = Source("FwdButton.html").Replace("class=\"btn ", "class=\"btn2 ", StringComparison.Ordinal);

        TemplateReloadResult r = TemplateReload.Apply(btn, edited);

        Assert.True(r.Status == TemplateReloadStatus.Applied, r.Message + " " + string.Join("; ", r.Diagnostics.Select(d => d.ToString())) + string.Join("; ", r.Causes));
        DomNode b = h.Dom.Require("#go");
        Assert.Contains("btn2", b.Classes);
        Assert.DoesNotContain("btn", b.Classes);
        Assert.Contains("wide", b.Classes);
        Assert.Equal("1", b.GetAttribute("data-k"));
        h.Dom.Click("#go");
        Assert.Equal(1, p.Clicks);
        Assert.Equal(1, btn.Presses);
    }
}
