using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class CustomElementTests
{
    private static (Harness H, Stage C, ProxyHost Host) Mount()
    {
        var h = new Harness();
        var host = new ProxyHost { Exists = n => h.Dom.Node(n) is not null };
        h.Context.ElementProxies = host;
        var c = new Stage { Source = "a.mp4", Volume = 3 };
        h.Mount(c);
        return (h, c, host);
    }

    private static int RawNode(Harness h) => h.Dom.Commits[0].Changes.Single(c => c is { Kind: ChangeKind.CreateElement, Name: "x-raw" }).Node;

    [Fact]
    public void MountingWritesThePropertiesAsPropertySetsAndTheRestAsAttributes()
    {
        (Harness h, _, _) = Mount();
        string last = h.Last();
        Assert.Contains("create <x-player> #2", last, StringComparison.Ordinal);
        Assert.Contains("prop #2 src='a.mp4'", last, StringComparison.Ordinal);
        Assert.Contains("prop #2 volume='3'", last, StringComparison.Ordinal);
        Assert.Contains("prop #2 muted='true'", last, StringComparison.Ordinal);
        Assert.Contains("attr #2 class='stage'", last, StringComparison.Ordinal);
        Assert.DoesNotContain("attr #2 src", last, StringComparison.Ordinal);
        Assert.DoesNotContain("attr #2 volume", last, StringComparison.Ordinal);
        Assert.Contains("create <span>", last, StringComparison.Ordinal);
        Assert.Contains("attr #3 slot='header'", last, StringComparison.Ordinal);
        Assert.Contains("create <x-raw>", last, StringComparison.Ordinal);
        Assert.Contains("attr #" + RawNode(h) + " label='plain'", last, StringComparison.Ordinal);
        Assert.Contains("attr #" + RawNode(h) + " count='0'", last, StringComparison.Ordinal);
        Assert.Contains("listen #" + RawNode(h) + " thing-happened", last, StringComparison.Ordinal);
        // The proxy's own events are C# events, not DOM listeners.
        Assert.DoesNotContain("listen #2", last, StringComparison.Ordinal);
        string html = h.Dom.ToHtml();
        Assert.Contains(".src=\"a.mp4\"", html, StringComparison.Ordinal);
        Assert.Contains("<span slot=\"header\">a.mp4</span></x-player>", html, StringComparison.Ordinal);
        Assert.Contains("<x-raw", html, StringComparison.Ordinal);
        Assert.EndsWith(">fallback</x-raw>", html, StringComparison.Ordinal);
    }

    private static Change Prop(Harness h, string name) => h.Dom.Commits.SelectMany(c => c.Changes).Last(c => c is { Kind: ChangeKind.SetProperty } && c.Name == name);

    [Fact]
    public void PropertySetsCarryTheValuesTypeAndTheTextForm()
    {
        (Harness h, Stage c, _) = Mount();
        Change vol = Prop(h, "volume");
        Assert.Equal((PropertyKind.Number, 3d, "3"), (vol.ValueKind, vol.Number, vol.Value));
        Change muted = Prop(h, "muted");
        Assert.Equal((PropertyKind.Boolean, 1d, "true"), (muted.ValueKind, muted.Number, muted.Value));
        Change src = Prop(h, "src");
        Assert.Equal((PropertyKind.Text, "a.mp4"), (src.ValueKind, src.Value));
        Change mode = Prop(h, "mode");
        Assert.Equal((PropertyKind.Text, "Once"), (mode.ValueKind, mode.Value));

        c.Volume = 2_000_000_007;
        Assert.Equal(2_000_000_007d, Prop(h, "volume").Number);

        c.Cap = 5;
        Assert.Equal((PropertyKind.Number, 5d), (Prop(h, "limit").ValueKind, Prop(h, "limit").Number));
        c.Cap = null;
        Change nul = Prop(h, "limit");
        Assert.Equal((PropertyKind.Null, null), (nul.ValueKind, nul.Value));
    }

    [Fact]
    public void AJsNameStatesThePropertyNameAndTheEventType()
    {
        (Harness h, Stage c, ProxyHost host) = Mount();
        Assert.Equal("a.mp4", Prop(h, "activeTab").Value);
        Assert.DoesNotContain(h.Dom.Commits.SelectMany(x => x.Changes), x => x.Name == "current");
        host.Players[2].RaiseTime(4.5);
        Assert.Equal(4.5, c.Seconds);
    }

    [Fact]
    public void TheTextOverloadStaysUntypedAndTheTypedOneNormalisesItsValue()
    {
        var h = new Harness();
        h.Context.SetProperty(1, "value", "x");
        Change plain = h.Dom.Commits.SelectMany(x => x.Changes).Last();
        Assert.Equal((PropertyKind.None, "x"), (plain.ValueKind, plain.Value));
        Assert.Equal((PropertyKind.Boolean, 0d), Roundtrip("false", PropertyKind.Boolean));
        Assert.Equal((PropertyKind.Number, 0d), Roundtrip("oops", PropertyKind.Number));
        Assert.Equal((PropertyKind.Number, 1.5d), Roundtrip("1.5", PropertyKind.Number));
        Assert.Equal((PropertyKind.Null, 0d), Roundtrip(null, PropertyKind.Text));
    }

    private static (PropertyKind, double) Roundtrip(string? text, PropertyKind kind)
    {
        var h = new Harness();
        h.Context.SetProperty(1, "p", text, kind);
        Change c = h.Dom.Commits.SelectMany(x => x.Changes).Last(x => x.Kind == ChangeKind.SetProperty);
        return (c.ValueKind, c.Number);
    }

    [Fact]
    public void AStateChangeSetsOnePropertyAndNothingElse()
    {
        (Harness h, Stage c, _) = Mount();
        h.Dom.ClearCommits();
        c.Volume = 7;
        Assert.Single(h.Dom.Commits);
        Assert.Equal("prop #2 volume='7'", h.Last());
    }

    [Fact]
    public void ProxyEventsReachTheHandlersAndAreUnsubscribedWhenTheComponentGoesAway()
    {
        (Harness h, Stage c, ProxyHost host) = Mount();
        PlayerProxy p = host.Players[2];
        Assert.Equal(2, p.Subscribers);
        p.RaiseTime(12.5);
        Assert.Equal(12.5, c.Seconds);
        p.RaiseReady();
        Assert.True(c.IsReady);
        h.Context.Unmount(c);
        Assert.Equal(0, p.Subscribers);
    }

    [Fact]
    public void AProxyIsAskedForOnlyAfterTheElementIsCommitted()
    {
        // Mount's host throws for a node the document does not have; mounting succeeding means no lookup happened during Build.
        (Harness h, Stage c, ProxyHost host) = Mount();
        Assert.NotNull(h.Dom.Node(2));
        Assert.Equal(2, host.Players[2].Subscribers);
        Assert.Same(host.Players[2], c.Player.Proxy);
    }

    [Fact]
    public void ARefReadBeforeTheCommitThrowsAndResolvesAfter()
    {
        var h = new Harness();
        var host = new ProxyHost { Exists = n => h.Dom.Node(n) is not null };
        h.Context.ElementProxies = host;
        var c = new Stage { Source = "a", Volume = 1 };
        InvalidOperationException? early = null;
        h.Context.Batch(() =>
        {
            h.Context.Mount(c);
            early = Record.Exception(() => _ = c.Player.Proxy) as InvalidOperationException;
        });
        Assert.NotNull(early);
        Assert.Contains("committed", early!.Message, StringComparison.Ordinal);
        Assert.Same(host.Players[2], c.Player.Proxy);
    }

    [Fact]
    public void TypedElementsMountedLaterInABlockAreSubscribedAfterTheirCommit()
    {
        var h = new Harness();
        var host = new ProxyHost { Exists = n => h.Dom.Node(n) is not null };
        h.Context.ElementProxies = host;
        var c = new StageLater();
        h.Mount(c);
        Assert.Empty(host.Players);

        c.Shown = true;
        PlayerProxy first = Assert.Single(host.Players.Values);
        Assert.Equal(1, first.Subscribers);
        first.RaiseReady();
        Assert.Equal(1, c.Readies);

        c.Ids = [7, 8];
        Assert.Equal(3, host.Players.Count);
        PlayerProxy[] rows = [.. host.Players.Values.Skip(1)];
        rows[1].RaiseTime(4.5);
        Assert.Equal(4.5, c.Seconds);

        c.Ids = [8];
        Assert.Equal(1, rows.Sum(r => r.Subscribers));
        rows.Single(r => r.Subscribers == 1).RaiseTime(9);
        Assert.Equal(9, c.Seconds);
        c.Shown = false;
        Assert.Equal(0, first.Subscribers);
    }

    [Fact]
    public void AnEventOnAnUntypedElementIsADomListener()
    {
        (Harness h, Stage c, _) = Mount();
        h.Context.Dispatch(RawNode(h), new DomEvent("thing-happened"));
        h.Context.Dispatch(RawNode(h), new DomEvent("thing-happened"));
        Assert.Equal(2, c.Raw);
        Assert.Contains("count='2'", Harness.Describe(h.Dom.Commits[^1]), StringComparison.Ordinal);
    }

    [Fact]
    public void RefGivesTheProxyAndTheElement()
    {
        (_, Stage c, ProxyHost host) = Mount();
        Assert.True(c.Player.IsBound);
        Assert.Equal(2, c.Player.Node);
        Assert.Same(host.Players[2], c.Player.Proxy);
        Assert.Equal(2, c.Player.Element.Node);
    }

    [Fact]
    public void WithoutAHostAMountThatNeedsAProxyExplains()
    {
        var h = new Harness();
        InvalidOperationException e = Assert.Throws<InvalidOperationException>(() => h.Mount(new Stage { Source = "a" }));
        Assert.Contains("ElementProxies", e.Message, StringComparison.Ordinal);
    }
}

public class ComponentRegistryTests
{
    [Fact]
    public void DefinedTagsCreateFreshComponentsAndAreListedInOrder()
    {
        var r = new ComponentRegistry();
        r.Define("x-stage", () => new Stage());
        r.Define("a-counter", () => new Counter());
        Assert.Equal(["a-counter", "x-stage"], r.Tags);
        Assert.True(r.IsDefined("x-stage"));
        Assert.False(r.IsDefined("x-other"));
        Assert.IsType<Stage>(r.Create("x-stage"));
        Assert.NotSame(r.Create("x-stage"), r.Create("x-stage"));
    }

    [Fact]
    public void BadOrRepeatedTagsAndUnknownTagsAreRejected()
    {
        var r = new ComponentRegistry();
        r.Define("x-stage", () => new Stage());
        Assert.Throws<ArgumentException>(() => r.Define("x-stage", () => new Stage()));
        Assert.Throws<ArgumentException>(() => r.Define("stage", () => new Stage()));
        Assert.Throws<ArgumentException>(() => r.Define("X-stage", () => new Stage()));
        Assert.Throws<ArgumentException>(() => r.Define("font-face", () => new Stage()));
        Assert.Throws<ArgumentNullException>(() => r.Define("x-n", null!));
        Assert.Throws<KeyNotFoundException>(() => r.Create("x-none"));
        r.Define("x-null", () => null!);
        Assert.Throws<InvalidOperationException>(() => r.Create("x-null"));
    }
}
