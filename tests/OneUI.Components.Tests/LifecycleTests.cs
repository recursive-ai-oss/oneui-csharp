using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class LifecycleTests
{
    [Fact]
    public void ChildrenAreMountedBeforeTheirParentAndDisposedAfterIt()
    {
        Life.Log.Clear();
        var h = new Harness();
        var life = new Life { Show = true };
        h.Context.Mount(life);
        Assert.Equal(["a.mounted", "b.mounted", "Life.mounted"], Life.Log);

        Life.Log.Clear();
        h.Context.Unmount(life);
        Assert.Equal(["Life.disposed", "a.disposed", "b.disposed"], Life.Log);
        Assert.Equal(string.Empty, h.Dom.ToHtml());
        Assert.False(life.IsMounted);
    }

    [Fact]
    public void AConditionalMountsAndDisposesItsComponents()
    {
        Life.Log.Clear();
        var h = new Harness();
        var life = h.Mount(new Life());
        Assert.Equal(["Life.mounted"], Life.Log);

        Life.Log.Clear();
        life.Show = true;
        Assert.Equal(["a.mounted", "b.mounted"], Life.Log);
        Assert.Equal("<div id=\"life\"><i>a</i><i>b</i><div></div></div>".Replace("<div></div>", string.Empty, StringComparison.Ordinal), h.Dom.ToHtml().Replace("\n", string.Empty, StringComparison.Ordinal));

        Life.Log.Clear();
        life.Show = false;
        Assert.Equal(["a.disposed", "b.disposed"], Life.Log);
        Assert.Equal("<div id=\"life\"></div>", h.Dom.ToHtml());
        Assert.Empty(life.Children);
    }

    [Fact]
    public void MountedRunsAfterTheCommitSoTheNodesExist()
    {
        var h = new Harness();
        bool existed = false;
        var probe = new Probe(() => existed = h.Dom.Query("#probe") is not null);
        h.Context.Mount(probe);
        Assert.True(existed);
    }

    private sealed class Probe(Action onMounted) : Component
    {
        protected override void Build(Scope scope, int parent, int before)
        {
            int e = scope.Element("div");
            scope.Attr(e, "id", "probe");
            scope.Insert(parent, e, before);
        }

        protected override void OnMounted() => onMounted();
    }
}
