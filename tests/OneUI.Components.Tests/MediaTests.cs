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

    [Fact]
    public void PictureInPictureIsRequestedFromAComponentAndRaisesItsEvents()
    {
        var h = new Harness();
        PipPlayer p = h.Mount(new PipPlayer());
        MediaElement m = p.Video.Media;
        Assert.False(m.PictureInPicture);
        Assert.True(m.RequestPictureInPicture());
        Assert.True(m.PictureInPicture);
        Assert.True(m.RequestPictureInPicture());
        Assert.True(m.ExitPictureInPicture());
        Assert.False(m.ExitPictureInPicture());
        Assert.False(m.PictureInPicture);
        m.DisablePictureInPicture = true;
        Assert.False(m.RequestPictureInPicture());
        Assert.Equal("enter;leave;", h.Dom.Text("p"));
    }

    [Fact]
    public void TheOtherMediaMembersReadAndWrite()
    {
        var h = new Harness();
        PipPlayer p = h.Mount(new PipPlayer());
        MediaElement m = p.Video.Media;
        m.DefaultPlaybackRate = 1.5;
        m.PreservesPitch = false;
        m.FastSeek(30);
        Assert.Equal((1.5, false, 30d), (m.DefaultPlaybackRate, m.PreservesPitch, m.CurrentTime));
        Assert.Equal("clip.mp4", m.CurrentSrc);
        Assert.Equal(new TimeRange(0, 60), Assert.Single(m.Buffered));
        Assert.Empty(m.Played);
        Assert.Equal("maybe", m.CanPlayType("video/mp4"));
        Assert.Equal("", m.CanPlayType("video/x-unknown"));
        Assert.Throws<ArgumentOutOfRangeException>(() => m.DefaultPlaybackRate = 0);
    }

    [Fact]
    public void CancelCloseAndToggleEventsReachMarkupHandlers()
    {
        var h = new Harness();
        h.Mount(new PipPlayer());
        h.Dom.Dispatch("dialog", id => new DomEvent("cancel") { Target = id });
        h.Dom.Dispatch("dialog", id => new DomEvent("close") { Target = id });
        h.Dom.Dispatch("dialog", id => new DomEvent("beforetoggle") { Target = id });
        h.Dom.Dispatch("details", id => new DomEvent("toggle") { Target = id });
        h.Dom.Dispatch("input", id => new DomEvent("cancel") { Target = id });
        Assert.Equal("cancel;close;before;toggle;cancel;", h.Dom.Text("p"));
    }
}
