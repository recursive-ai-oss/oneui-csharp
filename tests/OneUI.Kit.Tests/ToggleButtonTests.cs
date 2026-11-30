using System.Text.Json;

namespace OneUI.Kit.Tests;

public sealed class ToggleButtonTests
{
    private static JsonElement Dump(Screen s, string id)
    {
        using var doc = JsonDocument.Parse(s.Ui.DumpJson(s.Get(id), false, false));
        return doc.RootElement.Clone();
    }

    [Fact]
    public void ActivatingToggleButtonFlipsItsStateClassAndInspectJson()
    {
        var s = new Screen();
        var fast = false;
        s.Root.With(UiKit.ToggleButton("FAST", () => fast, v => fast = v, "fast"), UiKit.Button("Slow", () => { }, "slow"));
        s.Settle();

        var e = s.Get("fast");
        Assert.Equal(false, e.Pressed);
        Assert.DoesNotContain("pressed", e.Classes);
        Assert.False(Dump(s, "fast").GetProperty("pressed").GetBoolean());
        // A plain button is not a toggle: no pressed field at all.
        Assert.False(Dump(s, "slow").TryGetProperty("pressed", out _));
        Assert.Null(s.Get("slow").Pressed);

        s.Click(e);
        Assert.True(fast);
        Assert.True(e.Pressed);
        Assert.Contains("pressed", e.Classes);
        Assert.True(Dump(s, "fast").GetProperty("pressed").GetBoolean());
        Assert.Equal("FAST", Dump(s, "fast").GetProperty("text").GetString());

        // The keyboard does the same, and the state follows the game's value when the game changes it.
        s.Key("Enter");
        s.Settle();
        Assert.False(fast);
        fast = true;
        s.Settle();
        Assert.True(Dump(s, "fast").GetProperty("pressed").GetBoolean());
    }

    [Fact]
    public void ADisabledToggleStaysSwitchedOnAndDoesNotRespondToClicks()
    {
        var s = new Screen();
        var on = true;
        s.Root.With(UiKit.ToggleButton("FAST", () => on, v => on = v, "fast"));
        s.Settle();
        var e = s.Get("fast");
        e.IsEnabled = false;
        s.Settle();
        s.Click(e);
        Assert.True(on);
        Assert.True(Dump(s, "fast").GetProperty("pressed").GetBoolean());
        Assert.Contains("disabled", Dump(s, "fast").GetProperty("states").EnumerateArray().Select(x => x.GetString()));
    }
}
