# Media elements

A component drives an `<audio>` or `<video>` element through its `ElementRef`, and listens to the element's events in the template:

```html
<video ref="{Clip}" src="intro.mp4" controls on:timeupdate="Tick" on:ended="Done"></video>
```

```csharp
public ElementRef Clip { get; } = new();

protected override void OnMounted() => Clip.Media.Volume = 0.5;

private void Play() => Clip.Media.Play();
private void Tick() => Position = Clip.Media.CurrentTime;
```

`MediaElement` has the `HTMLMediaElement` properties and methods: `Play`, `Pause`, `Load`, `CurrentTime` (assigning seeks), `Duration`, `Paused`, `Ended`, `Volume`, `Muted`, `PlaybackRate`, `Loop`, `EnterFullscreen`, `ExitFullscreen`, and `State`, which reads them all at once as a `MediaState`. Calls are made on the UI thread, from an event handler, `OnMounted` or a timer (not while bindings are updating), and commit pending changes first so the element exists.

The events are the HTML Standard's media events (`loadstart`, `loadedmetadata`, `canplay`, `play`, `playing`, `pause`, `waiting`, `seeking`, `seeked`, `timeupdate`, `volumechange`, `ratechange`, `ended`, `error`, ...). They do not bubble; each carries a plain `DomEvent`. Read the details from the element's `State`.

The backend implements `IMediaHost`: the native app and the browser bridge do. A backend with no media (`UiContext.MediaHost` null) makes the calls throw `InvalidOperationException`. The reference document keeps a simple model (a 60 s clip, no clock) so a component's handlers can be tested.
