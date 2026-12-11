namespace OneUI.Components.Tests;

/// <summary>Removing the focused element makes the document fire blur and focusout at it after the removal is applied; its handlers must still run.</summary>
public class RemovedFocusListenerTests
{
    [Fact]
    public void ABlurHandlerOfARemovedNodeStillRunsUntilTheBackendReleasesIt()
    {
        var h = new Harness();
        var seen = new List<string>();
        int n = h.Context.CreateElement("input");
        void OnBlur(DomEvent e) => seen.Add(e.Type);
        h.Context.AddListener(n, "blur", OnBlur);
        h.Context.AddListener(n, "click", _ => seen.Add("click"));

        h.Context.RemoveListener(n, "blur", OnBlur, nodeRemoved: true);

        Assert.True(h.Context.Dispatch(n, new FocusEvent("blur")));
        Assert.True(h.Context.Dispatch(n, new FocusEvent("blur")));
        Assert.Equal(["blur", "blur"], seen);

        h.Context.ReleaseRemovedListeners();
        Assert.False(h.Context.Dispatch(n, new FocusEvent("blur")));
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void OtherEventTypesOfARemovedNodeAreDropped()
    {
        var h = new Harness();
        var seen = new List<string>();
        int n = h.Context.CreateElement("input");
        void OnClick(DomEvent e) => seen.Add(e.Type);
        h.Context.AddListener(n, "click", OnClick);
        h.Context.RemoveListener(n, "click", OnClick, nodeRemoved: true);
        Assert.False(h.Context.Dispatch(n, new MouseEvent("click")));
        Assert.Empty(seen);
    }
}
