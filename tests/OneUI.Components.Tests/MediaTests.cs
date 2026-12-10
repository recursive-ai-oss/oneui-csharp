using OneUI.Components.Tests.Samples;
using OneUI.Media;

namespace OneUI.Components.Tests;

public class MediaTests
{
    [Fact]
    public void AComponentDrivesAVideoAndSeesItsEventsAndState()
    {
        var h = new Harness();
        Player p = h.Mount(new Player());
        MediaElement m = p.Video.Media;
        Assert.True(m.Paused);
        Assert.Equal(60, m.Duration);

        m.Play();
        Assert.False(m.Paused);
        m.CurrentTime = 12.5;
        Assert.Equal(12.5, m.CurrentTime);
        m.Volume = 0.25;
        m.Muted = true;
        m.PlaybackRate = 2;
        m.Loop = true;
        m.Pause();

        MediaState s = m.State;
        Assert.Equal((0.25, true, 2d, true, true), (s.Volume, s.Muted, s.PlaybackRate, s.Loop, s.Paused));
        Assert.Equal("play;timeupdate;volume;volume;pause;", h.Dom.Text("p"));
        Assert.True(m.EnterFullscreen());
        Assert.True(m.State.Fullscreen);
        Assert.False(m.ExitFullscreen() && m.State.Fullscreen);
    }

    [Fact]
    public void ABadRateAndANonMediaElementAreRefused()
    {
        var h = new Harness();
        Player p = h.Mount(new Player());
        Assert.Throws<ArgumentOutOfRangeException>(() => p.Video.Media.PlaybackRate = 0);
        var plain = new Counter();
        h.Mount(plain);
        Assert.Throws<InvalidOperationException>(() => new ElementRef().Media);
    }
}
