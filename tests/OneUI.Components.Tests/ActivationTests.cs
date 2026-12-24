using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

/// <summary>What a listener changes is in the document before the default action looks at it.</summary>
public class ActivationTests
{
    private readonly Harness _h = new();
    private readonly Activation _a;

    public ActivationTests() => _a = _h.Mount(new Activation());

    [Theory]
    [InlineData("disable", "#send")]
    [InlineData("remove", "#send")]
    [InlineData("retype", "#send")]
    [InlineData("disable", "#inner")]
    [InlineData("remove", "#inner")]
    public void AClickListenerStopsTheSubmit(string what, string target)
    {
        _a.OnClick = what;
        _h.Dom.Click(target);
        Assert.Equal(0, _a.Submits);
    }

    [Fact]
    public void AClickListenerStopsTheSubmitInsideACallersBatch()
    {
        _a.OnClick = "disable";
        _h.Context.Batch(() => _h.Dom.Click("#send"));
        Assert.Equal(0, _a.Submits);
    }

    [Theory]
    [InlineData("disable", "Enter", true)]
    [InlineData("remove", "Enter", true)]
    [InlineData("retype", "Enter", true)]
    [InlineData("disable", " ", true)]
    [InlineData("remove", " ", true)]
    [InlineData("disable", " ", false)]
    [InlineData("remove", " ", false)]
    [InlineData("retype", " ", false)]
    public void AKeyListenerStopsTheSubmit(string what, string key, bool onDown)
    {
        if (onDown)
        {
            _a.OnKeyDown = what;
        }
        else
        {
            _a.OnKeyUp = what;
        }

        _h.Dom.Press("#send", key);
        Assert.Equal(0, _a.Submits);
    }

    [Fact]
    public void AnUnchangedButtonStillSubmits()
    {
        _h.Dom.Click("#inner");
        _h.Dom.Press("#send", "Enter");
        _h.Dom.Press("#send", " ");
        Assert.Equal(3, _a.Submits);
    }

    [Fact]
    public void ALabelUsesTheForItHasAfterItsListenersRan()
    {
        _h.Dom.Click("#label");
        Assert.Equal((0, 1), (_a.First, _a.Second));
    }

    [Fact]
    public void ACheckedRadioButtonRaisesNothingWhenClicked()
    {
        _h.Dom.Click("#radio");
        Assert.Equal(0, _a.Changes);
    }

    [Fact]
    public void ACanceledClickLeavesTheGroupAsItWas()
    {
        _h.Dom.Click("#other");
        Assert.Equal("true", _h.Dom.Require("#radio").GetProperty("checked"));
        Assert.Equal("false", _h.Dom.Require("#other").GetProperty("checked"));
    }

    [Fact]
    public void ACheckboxHasChangedWhenItsClickListenerRuns()
    {
        _h.Dom.Click("#box");
        Assert.Equal("true", _h.Dom.Require("#box").GetProperty("checked"));
        Assert.Equal(1, _a.Changes);
    }

    [Fact]
    public void AMediaEventNameBubblesFromElementsThatAreNotMedia()
    {
        _h.Dom.Dispatch("#custom", id => new DomEvent("play") { Target = id });
        Assert.Equal(1, _a.Plays);
        _h.Dom.Dispatch("#video", id => new DomEvent("play") { Target = id });
        Assert.Equal(1, _a.Plays);
    }

    [Fact]
    public void CharacterReferencesInExpressionsAreDecodedOutsideLiterals()
    {
        Assert.Equal("a & b", _h.Dom.Require("#quoted").GetAttribute("title"));
        Assert.Equal("&amp;", _h.Dom.Text("#quoted"));
    }
}
