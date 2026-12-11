using OneUI.Canvas;
using OneUI;
using OneUI.AotSmoke;
using OneUI.Components;
using OneUI.Components.Reference;
using OneUI.HotReload;
using OneUI.Kit;

// Builds a small screen with the C# builder and the kit, styles and lays it out, then clicks a button and types into a field.
// Exits with 1 when any step does not produce the expected state, so a trimmed or ahead-of-time build that lost something fails.
var clicks = 0;
var name = "";
var tree = new UiTree();
tree.SetViewport(640, 360, 1);
var kit = new KitHost(tree);
var field = UiKit.TextInput(() => name, v => name = v, "Name", id: "name");
var screen = Ui.Column(
    Ui.Label("Hello"),
    field.Width(300),
    UiKit.Button("Count", () => clicks++, "count")).Padding(16).Gap(8);
tree.Root.Add(kit.AttachTo(screen));

void Settle()
{
    for (var i = 0; i < 3; i++)
    {
        kit.Advance(0);
        tree.Frame();
    }
}

Settle();

var button = tree.Find("count") ?? throw new InvalidOperationException("button not found");
var r = button.AbsoluteBounds;
kit.Dispatch(UiEvent.PointerMove(r.X + (r.Width / 2), r.Y + (r.Height / 2)));
kit.Dispatch(UiEvent.PointerDown(r.X + (r.Width / 2), r.Y + (r.Height / 2)));
kit.Dispatch(UiEvent.PointerUp(r.X + (r.Width / 2), r.Y + (r.Height / 2)));
Settle();

if (!tree.Focus(field))
{
    Console.WriteLine("field cannot take focus");
    return 1;
}

Settle();
kit.Dispatch(UiEvent.TextInput("Ada"));
Settle();

var list = tree.DisplayList.ToText();
Console.WriteLine($"clicks={clicks} name={name} field={field.FieldText} caret={field.CaretIndex} button={r.Width:0}x{r.Height:0} displayListBytes={list.Length}");
bool treeOk = clicks == 1 && name == "Ada" && field.FieldText == "Ada" && r.Width > 0 && list.Contains("Hello", StringComparison.Ordinal);

// A markup component: generated create and update code, a keyed list, a conditional and two-way binding, on the reference document.
var dom = new ReferenceDocument();
var ctx = new UiContext(dom);
dom.Context = ctx;
SmokeList smokeList = ctx.Mount(new SmokeList());
dom.Input("#draft", "milk");
dom.Click("#add");
dom.Input("#draft", "eggs");
dom.Click("#add");
dom.Click("li:first-child button");
string html = dom.ToHtml();
bool markupOk = dom.QueryAll("li").Count == 1 && dom.Text("li span") == "eggs" && dom.Text("#total") == "1 left"
    && ctx.TryGetState("SmokeList/Draft", out object? draft) && (string?)draft == "";
Console.WriteLine($"markup={markupOk} html={html.Length} commits={dom.Commits.Count}");

// A component from another assembly with its stylesheet, an inline SVG icon with a bound attribute, and a focus request through an ElementRef.
var dom2 = new ReferenceDocument();
var ctx2 = new UiContext(dom2);
dom2.Context = ctx2;
var icons = new SmokeIcons();
ctx2.Mount(icons);
icons.Tint = "green";
bool libraryOk = dom2.Text("section h3") == "Smoke" && dom2.StyleSheets.Any(s => s.Css.Contains(".lib-card", StringComparison.Ordinal));
bool svgOk = dom2.Require("svg.lib-icon").IsSvg && dom2.Require("svg.lib-icon").GetAttribute("stroke") == "green" && dom2.Require("path").Namespace == ChangeSetProtocol.SvgNamespace;
dom2.Click("#go");
bool focusOk = dom2.IsFocused("#field") && dom2.Commits.SelectMany(c => c.Changes).Any(c => c.Kind == ChangeKind.Focus);
Console.WriteLine($"library={libraryOk} svg={svgOk} focus={focusOk} protocol={ChangeSetProtocol.Version}");

// Timers on a manual clock, and the layout and focus queries.
var clock = new ManualScheduler();
ctx2.Scheduler = clock;
int fired = 0;
using IDisposable every = ctx2.SetInterval(TimeSpan.FromSeconds(1), () => fired++);
clock.Advance(TimeSpan.FromSeconds(3));
dom2.SetBox("svg.lib-icon", new DomRect(5, 6, 16, 16));
DomRect? box = ctx2.GetBoundingClientRect(dom2.Require("svg.lib-icon").Id);
bool queriesOk = fired == 3 && box?.Right == 21 && ctx2.GetViewportSize().Width > 0 && ctx2.GetTabbableNodes(dom2.Root.Id).Count > 0;
Console.WriteLine($"timers={fired} box={box} queries={queriesOk}");

// Template reload: a development build re-applies an edited template in place and keeps state; a release build has none of it.
const string EditedList = """
    <div class="edited">
      <input id="draft" bind:value="Draft" />
      <button id="add" on:click="Add" disabled="{Draft.Length == 0}">Add</button>
      <ul>
        <template each="{Items}" item="item" key="{item}">
          <li><span>{item}</span> <button on:click="{Remove(item)}">x</button></li>
        </template>
      </ul>
      <template if="{Items.Count > 0}"><p id="total">{Items.Count} left</p></template>
      <template else><p id="total">nothing</p></template>
    </div>
    """;
dom.Input("#draft", "bread");
TemplateReloadStatus reload = TemplateReload.Apply(smokeList, EditedList).Status;
bool reloadOk = TemplateReload.IsAvailable
    ? reload == TemplateReloadStatus.Applied && dom.Query("div.edited") is not null && dom.Text("#total") == "1 left" && dom.Require("#draft").GetProperty("value") == "bread" && smokeList.Draft == "bread"
    : reload == TemplateReloadStatus.Unavailable;
Console.WriteLine($"reload={reload} available={TemplateReload.IsAvailable} ok={reloadOk}");

// Custom elements: a typed proxy (property sets, a C# event, a ref) and an untyped element, and the registry.
var dom3 = new ReferenceDocument();
var ctx3 = new UiContext(dom3);
dom3.Context = ctx3;
var meterHost = new MeterHost();
ctx3.ElementProxies = meterHost;
var elements = new SmokeElements { Level = 4 };
ctx3.Mount(elements);
elements.Level = 5;
meterHost.Proxy.Raise(9);
dom3.Dispatch("x-plain", _ => new DomEvent("anything"));
var registry = new ComponentRegistry();
registry.Define("x-elements", () => new SmokeElements());
bool elementsOk = dom3.Commits.SelectMany(c => c.Changes).Count(c => c.Kind == ChangeKind.SetProperty && c.Name == "level") == 2
    && elements.Seen == 10 && elements.Meter.Proxy == meterHost.Proxy && registry.Create("x-elements") is SmokeElements;
Console.WriteLine($"elements={elementsOk} seen={elements.Seen}");
// A canvas: drawing is recorded and reaches the backend with the commit; hit testing answers in managed code.
var dom4 = new ReferenceDocument();
var ctx4 = new UiContext(dom4);
dom4.Context = ctx4;
var smokeCanvas = new SmokeCanvas();
ctx4.Mount(smokeCanvas);
smokeCanvas.Paint();
var canvas = smokeCanvas.Surface.GetContext2D();
canvas.BeginPath();
canvas.Arc(60, 40, 20, 0, Math.PI * 2);
bool canvasOk = dom4.CanvasFrames(smokeCanvas.Surface.Node).Count >= 1 && dom4.CanvasCommands(smokeCanvas.Surface.Node).Count > 6
    && canvas.IsPointInPath(60, 40) && !canvas.IsPointInPath(100, 5) && canvas.MeasureText("abc").Width > 0
    && canvas.IsPointInStroke(40, 40) && dom4.CanvasCommands(smokeCanvas.Surface.Node).Any(c => c.Op == CanvasOp.UpdateGradient) && !canvas.IsPointInStroke(60, 40);
Console.WriteLine($"canvas={canvasOk} commands={dom4.CanvasCommands(smokeCanvas.Surface.Node).Count}");
// Listeners on the window and the document, and an interpolated binding.
var dom5 = new ReferenceDocument();
var ctx5 = new UiContext(dom5);
dom5.Context = ctx5;
ctx5.Mount(new SmokePage());
dom5.RaiseOnWindow(new ResizeEvent { InnerWidth = 640 });
dom5.RaiseOnWindow(new DomEvent("beforeprint"));
dom5.RaiseOnDocument(new VisibilityChangeEvent { Hidden = true });
bool pageOk = dom5.Text("#page") == "640xprint, hidden=True" && dom5.WindowListens("resize") && dom5.DocumentListens("visibilitychange");
Console.WriteLine($"page={pageOk}");
// Picture-in-picture from a component, and the dialog events.
var dom6 = new ReferenceDocument();
var ctx6 = new UiContext(dom6);
dom6.Context = ctx6;
var smokeMedia = new SmokeMedia();
ctx6.Mount(smokeMedia);
bool entered = smokeMedia.Video.Media.RequestPictureInPicture() && smokeMedia.Video.Media.PictureInPicture;
smokeMedia.Video.Media.ExitPictureInPicture();
dom6.Dispatch("dialog", id => new DomEvent("cancel") { Target = id });
dom6.Dispatch("dialog", id => new DomEvent("close") { Target = id });
bool mediaOk = entered && dom6.Text("#media") == "in;out;cancel;close;";
Console.WriteLine($"media={mediaOk}");
var dom7 = new ReferenceDocument();
var ctx7 = new UiContext(dom7);
dom7.Context = ctx7;
var smokeDialogs = new SmokeDialogs();
ctx7.Mount(smokeDialogs);
smokeDialogs.Dlg.ShowModal();
bool modalOpen = smokeDialogs.Dlg.IsDialogOpen && dom7.Query("dialog:modal") is not null;
smokeDialogs.Dlg.Close("ok");
bool popOk = smokeDialogs.Pop.TogglePopover() && smokeDialogs.Pop.IsPopoverOpen;
smokeDialogs.Pop.HidePopover();
bool dialogsOk = modalOpen && smokeDialogs.Dlg.ReturnValue == "ok" && !smokeDialogs.Dlg.IsDialogOpen && popOk && !smokeDialogs.Pop.IsPopoverOpen;
Console.WriteLine($"dialogs={dialogsOk}");
var dom8 = new ReferenceDocument();
var ctx8 = new UiContext(dom8);
dom8.Context = ctx8;
ctx8.Mount(new SmokeStates());
bool statesOk = dom8.Text("#states .link") == "link" && dom8.StyleSheets.Any(s => s.Css.Contains("::spelling-error", StringComparison.Ordinal) && s.Css.Contains(":visited", StringComparison.Ordinal));
Console.WriteLine($"states={statesOk}");
var dom9 = new ReferenceDocument();
var ctx9 = new UiContext(dom9);
dom9.Context = ctx9;
SmokeForward forward = ctx9.Mount(new SmokeForward());
dom9.Click("#fwd");
forward.Mood = "sad";
var fwdNode = dom9.Require("#fwd");
bool forwardOk = forward.Clicks == 1 && fwdNode.GetAttribute("data-k") == "1" && fwdNode.Style["margin-left"] == "4px"
    && fwdNode.Classes.Contains("inner") && fwdNode.Classes.Contains("outer") && fwdNode.Classes.Contains("sad") && !fwdNode.Classes.Contains("glad");
Console.WriteLine($"forward={forwardOk}");
return forwardOk && statesOk && dialogsOk && treeOk && mediaOk && pageOk && canvasOk && elementsOk && markupOk && libraryOk && svgOk && focusOk && queriesOk && reloadOk ? 0 : 1;
