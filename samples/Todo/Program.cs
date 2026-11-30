using OneUI.Components;
using OneUI.Components.Reference;
using TodoSample;

// Runs the sample against the reference document: types an item, adds it, ticks it, and prints the document after each step.
var dom = new ReferenceDocument();
var ctx = new UiContext(dom);
dom.Context = ctx;
ctx.Mount(new TodoApp());

void Show(string step) => Console.WriteLine($"-- {step}\n{dom.ToHtml(indent: true)}");

Show("start");
dom.Input("#new-title", "Write the docs");
dom.Press("#new-title", "Enter");
Show("after Enter");
dom.Click(".row input");
Show("after ticking the row");
return dom.Text(".summary") == "0 of 1 left" ? 0 : 1;
