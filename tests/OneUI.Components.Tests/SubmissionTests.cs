using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class SubmissionTests
{
    private static (Harness, Submission) Mount()
    {
        var h = new Harness();
        Submission s = h.Mount(new Submission());
        h.Dom.Input("#name", "Ada");
        return (h, s);
    }

    [Theory]
    [InlineData("#go", "click submit bubbled ")]
    [InlineData("#inner", "click submit bubbled ")]
    [InlineData("#label", "click submit bubbled ")]
    [InlineData("#outside", "submit bubbled ")]
    [InlineData("#plain", "")]
    [InlineData("#reset", "")]
    public void ClickingSubmitsThroughSubmitButtonsOnly(string selector, string log)
    {
        (Harness h, Submission s) = Mount();
        h.Dom.Click(selector);
        Assert.Equal(log, s.Log);
    }

    [Fact]
    public void EnterInAFieldClicksTheDefaultButton()
    {
        (Harness h, Submission s) = Mount();
        h.Dom.Press("#name", "Enter");
        Assert.Equal("click submit bubbled ", s.Log);
    }

    [Theory]
    [InlineData("#only", "submit bubbled ")]
    [InlineData("#box", "")]
    [InlineData("#first", "")]
    [InlineData("#offField", "")]
    public void EnterWithoutAUsableButton(string selector, string log)
    {
        (Harness h, Submission s) = Mount();
        h.Dom.Press(selector, "Enter");
        Assert.Equal(log, s.Log);
    }

    [Theory]
    [InlineData("#name", "")]
    [InlineData("#mail", "not an address")]
    public void AnInvalidFieldStopsSubmissionUnlessChecksAreSkipped(string field, string value)
    {
        (Harness h, Submission s) = Mount();
        h.Dom.Input(field, value);
        h.Dom.Click("#go");
        Assert.DoesNotContain("submit", s.Log, StringComparison.Ordinal);
        Assert.Equal(field == "#name" ? "click invalid " : "click ", s.Log);

        s.Log = "";
        h.Dom.Click("#skip");
        Assert.Equal("submit bubbled ", s.Log);
    }

    [Fact]
    public void ADialogFormClosesItsDialog()
    {
        (Harness h, _) = Mount();
        h.Dom.Click("#ok");
        Assert.Null(h.Dom.Require("#d").GetAttribute("open"));
        Assert.Equal("yes", h.Dom.Require("#d").GetProperty("returnValue"));
    }

    [Fact]
    public void AnUnknownPopoverValueIsManual()
    {
        (Harness h, _) = Mount();
        Assert.Equal("manual", h.Context.GetElementState(h.Dom.Require("#pop").Id)!.Value.Popover);
    }
}
