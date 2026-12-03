using System.Runtime.CompilerServices;
using OneUI.Components.Tests.Samples;
using OneUI.Components.Reference;
using OneUI.HotReload;

namespace OneUI.Components.Tests;

public class HotReloadTests
{
    private static readonly string Dir = Path.GetDirectoryName(ThisFile())!;

    private static string ThisFile([CallerFilePath] string path = "") => path;

    private static string Original => File.ReadAllText(Path.Combine(Dir, "Samples", "ReloadPanel.html"));

    private static string Edit(string from, string to)
    {
        string t = Original;
        Assert.Contains(from, t);
        return t.Replace(from, to, StringComparison.Ordinal);
    }

    private static (Harness H, ReloadPanel P) Mounted()
    {
        var h = new Harness();
        var p = h.Mount(new ReloadPanel());
        return (h, p);
    }

    [Fact]
    public void StaticMarkupChangesKeepStateTypedTextAndFocus()
    {
        (Harness h, ReloadPanel p) = Mounted();
        h.Dom.Click("#inc");
        h.Dom.Click("#inc");
        h.Dom.Click("#inc");
        h.Dom.Input("#draft", "half a sentence");
        h.Dom.Input("#bound", "bound text");
        h.Dom.Focus("#draft");
        int draftId = h.Dom.Require("#draft").Id;
        int incId = h.Dom.Require("#inc").Id;
        h.Dom.ClearCommits();

        TemplateReloadResult r = TemplateReload.Apply(p, Edit("<h2 id=\"title\">Notes</h2>", "<h2 id=\"title\" class=\"big\">Notes, edited</h2>\n  <hr />"));

        Assert.Equal(TemplateReloadStatus.Applied, r.Status);
        Assert.Equal(3, p.Count);
        Assert.Equal("Notes, edited", h.Dom.Text("#title"));
        Assert.Equal("big", h.Dom.Require("#title").GetAttribute("class"));
        Assert.NotNull(h.Dom.Query("hr"));
        Assert.Equal(draftId, h.Dom.Require("#draft").Id);
        Assert.Equal(incId, h.Dom.Require("#inc").Id);
        Assert.Equal("half a sentence", h.Dom.Require("#draft").GetProperty("value"));
        Assert.True(h.Dom.IsFocused("#draft"));
        Assert.Equal("Count 3", h.Dom.Text("#inc"));

        // The commit creates only the new nodes; the old ones are reused, not recreated.
        Assert.Single(h.Dom.Commits);
        Assert.Equal(1, h.Dom.Commits[0].Changes.Count(c => c.Kind == ChangeKind.CreateElement));
        Assert.DoesNotContain(h.Dom.Commits[0].Changes, c => c.Kind == ChangeKind.Remove);

        // The rebuilt handlers and bindings are live.
        h.Dom.Click("#inc");
        Assert.Equal("Count 4", h.Dom.Text("#inc"));
        h.Dom.Input("#bound", "again");
        Assert.Equal("again", h.Dom.Text("#tone"));
    }

    [Fact]
    public void ReorderedElementsMoveTheSameNodes()
    {
        (Harness h, ReloadPanel p) = Mounted();
        h.Dom.Input("#draft", "kept");
        int toneId = h.Dom.Require("#tone").Id;
        int draftId = h.Dom.Require("#draft").Id;
        string original = Original;
        string tone = "  <p id=\"tone\" class=\"{Tone}\">{Text}</p>\n";
        Assert.Contains(tone, original);
        string moved = original.Replace(tone, "", StringComparison.Ordinal).Replace("  <h2 id=\"title\">Notes</h2>\n", "  <h2 id=\"title\">Notes</h2>\n" + tone, StringComparison.Ordinal);

        TemplateReloadResult r = TemplateReload.Apply(p, moved);

        Assert.Equal(TemplateReloadStatus.Applied, r.Status);
        string[] ids = h.Dom.QueryAll(".panel > *").Select(n => n.GetAttribute("id") ?? n.Tag!).ToArray();
        Assert.Equal(["title", "tone", "draft", "bound", "inc", "ul", "button"], ids.Take(7).ToArray());
        Assert.Equal(toneId, h.Dom.Require("#tone").Id);
        Assert.Equal(draftId, h.Dom.Require("#draft").Id);
        Assert.Equal("kept", h.Dom.Require("#draft").GetProperty("value"));
        Assert.DoesNotContain(h.Dom.Commits[^1].Changes, c => c.Kind == ChangeKind.Remove);
    }

    [Fact]
    public void ChangedAttributeAndClassExpressionsReuseExistingMembers()
    {
        (Harness h, ReloadPanel p) = Mounted();
        h.Dom.Click("#inc");

        TemplateReloadResult r = TemplateReload.Apply(p, Edit(
            "<p id=\"tone\" class=\"{Tone}\">{Text}</p>",
            "<p id=\"tone\" class=\"mood-{Tone}\" data-count=\"{Count}\" class:loud=\"{Show}\" title=\"{Text} / {Count}\">{Text}</p>"));

        Assert.Equal(TemplateReloadStatus.Applied, r.Status);
        DomNode tone = h.Dom.Require("#tone");
        Assert.Equal("mood-calm", tone.GetAttribute("class"));
        Assert.Equal("1", tone.GetAttribute("data-count"));
        p.Count = 7;
        p.Tone = "wild";
        p.Show = true;
        Assert.Equal("7", h.Dom.Require("#tone").GetAttribute("data-count"));
        Assert.Contains("loud", h.Dom.Require("#tone").Classes);
        Assert.Contains("mood-wild", h.Dom.Require("#tone").Classes);
        Assert.Equal(" / 7", h.Dom.Require("#tone").GetAttribute("title"));
    }

    [Fact]
    public void ABlockOverExistingStateCanBeAddedAndTheOldOnesStayLive()
    {
        (Harness h, ReloadPanel p) = Mounted();
        string edited = Edit("<ul>", "<template if=\"{Show}\"><em id=\"flag\">on</em></template>\n  <template else><em id=\"flag\">off</em></template>\n  <ul>")
            .Replace("</ul>", "</ul>\n  <ol>\n    <template each=\"{People}\" item=\"name\" index=\"i\" key=\"{name}\"><li class=\"again\">{name}</li></template>\n  </ol>", StringComparison.Ordinal);

        TemplateReloadResult r = TemplateReload.Apply(p, edited);

        Assert.Equal(TemplateReloadStatus.Applied, r.Status);
        Assert.Equal("off", h.Dom.Text("#flag"));
        Assert.Equal(["ann", "bo"], h.Dom.QueryAll("ol li").Select(n => n.TextContent).ToArray());
        p.Show = true;
        Assert.Equal("on", h.Dom.Text("#flag"));
        p.People = ["ann", "bo", "cy"];
        Assert.Equal(3, h.Dom.QueryAll("ol li").Count);
        Assert.Equal(["0: ann", "1: bo", "2: cy"], h.Dom.QueryAll("ul li").Select(n => n.TextContent).ToArray());
    }

    [Fact]
    public void ChildComponentStateSurvivesWhereTheTagDoes()
    {
        (Harness h, ReloadPanel p) = Mounted();
        h.Dom.Input("#bound", "hi");
        h.Dom.Click(".badge");
        h.Dom.Click(".badge");
        ReloadBadge before = Assert.IsType<ReloadBadge>(Assert.Single(p.Children));

        TemplateReloadResult r = TemplateReload.Apply(p, Edit("<ReloadBadge Label=\"{Text}\" />", "<footer><ReloadBadge Label=\"{Text}\" /></footer>"));

        Assert.Equal(TemplateReloadStatus.Applied, r.Status);
        Assert.Same(before, Assert.Single(p.Children));
        Assert.Equal(2, before.Clicks);
        Assert.Equal("hi: 2", h.Dom.Text("footer .badge"));
        h.Dom.Click(".badge");
        Assert.Equal("hi: 3", h.Dom.Text("footer .badge"));
        h.Dom.Input("#bound", "yo");
        Assert.Equal("yo: 3", h.Dom.Text("footer .badge"));
    }

    [Fact]
    public void ListRowsKeepTheirNodesAcrossARebuild()
    {
        (Harness h, ReloadPanel p) = Mounted();
        int[] rows = h.Dom.QueryAll("ul li").Select(n => n.Id).ToArray();

        TemplateReloadResult r = TemplateReload.Apply(p, Edit("<li>{i}: {name}</li>", "<li class=\"row\">#{i} {name}</li>"));

        Assert.Equal(TemplateReloadStatus.Applied, r.Status);
        Assert.Equal(rows, h.Dom.QueryAll("ul li").Select(n => n.Id).ToArray());
        Assert.Equal(["#0 ann", "#1 bo"], h.Dom.QueryAll("ul li").Select(n => n.TextContent).ToArray());
    }

    [Fact]
    public void WhatTheTableDoesNotHaveIsReportedAsNeedsRebuildAndNothingChanges()
    {
        (Harness h, ReloadPanel p) = Mounted();
        string before = h.Dom.ToHtml();
        h.Dom.ClearCommits();

        TemplateReloadResult newMember = TemplateReload.Apply(p, Edit("<h2 id=\"title\">Notes</h2>", "<h2 id=\"title\">{Heading}</h2>"));
        TemplateReloadResult changedExpression = TemplateReload.Apply(p, Edit("Count {Count}", "Count {Count + 1}"));
        TemplateReloadResult newHandler = TemplateReload.Apply(p, Edit("on:click=\"Increment\"", "on:click=\"Reset\""));
        TemplateReloadResult newComponent = TemplateReload.Apply(p, Edit("<ReloadBadge Label=\"{Text}\" />", "<Card />"));

        foreach (TemplateReloadResult r in new[] { newMember, changedExpression, newHandler, newComponent })
        {
            Assert.Equal(TemplateReloadStatus.NeedsRebuild, r.Status);
        }

        Assert.Contains("{Heading}", Assert.Single(newMember.Causes));
        Assert.Contains("ReloadPanel.html(2,", newMember.Causes[0]);
        Assert.Contains("{Count + 1}", changedExpression.Causes[0]);
        Assert.Contains("'Reset'", newHandler.Causes[0]);
        Assert.Contains("<Card>", newComponent.Causes[0]);
        Assert.Equal(before, h.Dom.ToHtml());
        Assert.Empty(h.Dom.Commits);
    }

    [Fact]
    public void TemplateErrorsComeBackAsTheCompilersDiagnosticsWithPositions()
    {
        (Harness h, ReloadPanel p) = Mounted();
        string before = h.Dom.ToHtml();

        TemplateReloadResult unknownElement = TemplateReload.Apply(p, Edit("<h2 id=\"title\">Notes</h2>", "<h2 id=\"title\">Notes</h2>\n  <blink>no</blink>"));
        TemplateReloadResult unknownAttribute = TemplateReload.Apply(p, Edit("placeholder=\"type here\"", "placeholdr=\"type here\""));
        TemplateReloadResult unknownEvent = TemplateReload.Apply(p, Edit("on:click=\"Increment\"", "on:clik=\"Increment\""));
        TemplateReloadResult unknownCss = TemplateReload.Apply(p, Edit("<h2 id=\"title\">", "<h2 id=\"title\" style=\"colour: red\">"));
        TemplateReloadResult unclosed = TemplateReload.Apply(p, Edit("</ul>", "</div>"));

        Assert.Equal(TemplateReloadStatus.Rejected, unknownElement.Status);
        TemplateDiagnostic d = Assert.Single(unknownElement.Diagnostics);
        Assert.Equal("OUI0010", d.Id);
        Assert.Equal(3, d.Line);
        Assert.Equal(3, d.Column);
        Assert.Contains("blink", d.Message);
        Assert.EndsWith("ReloadPanel.html", d.File);
        Assert.Equal("OUI0011", Assert.Single(unknownAttribute.Diagnostics).Id);
        Assert.Equal("OUI0020", Assert.Single(unknownEvent.Diagnostics).Id);
        Assert.Equal("OUI0101", Assert.Single(unknownCss.Diagnostics).Id);
        Assert.Equal("OUI0004", unclosed.Diagnostics[0].Id);
        Assert.Equal(before, h.Dom.ToHtml());
    }

    [Fact]
    public void ElementsKnowTheirTemplateLine()
    {
        (Harness h, ReloadPanel p) = Mounted();
        Assert.True(h.Context.TryGetSource(h.Dom.Require("#inc").Id, out SourceLocation at));
        Assert.EndsWith("ReloadPanel.html", at.File);
        Assert.Equal(5, at.Line);
        Assert.Equal(3, at.Column);

        TemplateReload.Apply(p, Edit("<h2 id=\"title\">Notes</h2>", "<h2 id=\"title\">Notes</h2>\n\n\n"));
        Assert.True(h.Context.TryGetSource(h.Dom.Require("#inc").Id, out at));
        Assert.Equal(8, at.Line);
    }

    [Fact]
    public void StateCanBeSetByNameForARestart()
    {
        (Harness h, ReloadPanel p) = Mounted();
        Assert.True(p.TrySetState("Count", 5));
        Assert.True(p.TrySetState("Text", "carried"));
        Assert.False(p.TrySetState("Count", "not a number"));
        Assert.False(p.TrySetState("Nope", 1));
        Assert.Equal("Count 5", h.Dom.Text("#inc"));
        Assert.Equal("carried", h.Dom.Text("#tone"));
    }

    [Fact]
    public void ARepeatedRebuildOfTheSameTemplateChangesNothingVisible()
    {
        (Harness h, ReloadPanel p) = Mounted();
        h.Dom.Input("#draft", "typed");
        string html = h.Dom.ToHtml();
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(TemplateReloadStatus.Applied, TemplateReload.Apply(p, Original).Status);
        }

        Assert.Equal(html, h.Dom.ToHtml());
        Assert.DoesNotContain(h.Dom.Commits[^1].Changes, c => c.Kind is ChangeKind.CreateElement or ChangeKind.CreateText or ChangeKind.Remove);
    }

    [Fact]
    public void ComponentsWithoutATableAreUnavailable()
    {
        var h = new Harness();
        var hand = h.Mount(new HandWrittenProbe());
        Assert.Equal(TemplateReloadStatus.Unavailable, TemplateReload.Apply(hand, "<p></p>").Status);
        Assert.Equal(TemplateReloadStatus.Unavailable, TemplateReload.Apply(new ReloadPanel(), "<p></p>").Status);
    }

    private sealed class HandWrittenProbe : Component
    {
        protected override void Build(Scope scope, int parent, int before)
        {
        }
    }
}
