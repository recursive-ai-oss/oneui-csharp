using OneUI;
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
return clicks == 1 && name == "Ada" && field.FieldText == "Ada" && r.Width > 0 && list.Contains("Hello", StringComparison.Ordinal) ? 0 : 1;
