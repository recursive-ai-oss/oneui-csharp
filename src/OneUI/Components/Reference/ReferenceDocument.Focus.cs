using System.Linq;

namespace OneUI.Components.Reference;

// Keyboard focus and the default actions of clicks and keys, following the HTML Standard (focus, label activation, activation
// behavior of buttons and checkboxes) closely enough that component tests need no helpers of their own.
public sealed partial class ReferenceDocument
{
    private readonly List<Action> _focusEvents = [];

    /// <summary>
    /// The element that has keyboard focus (the DOM's <c>document.activeElement</c>), or <see langword="null"/> when none has (the
    /// document's body has it). It moves with <see cref="ChangeKind.Focus"/>, a click on a focusable element, Tab, and
    /// <see cref="Focus(string)"/>; it is cleared when the focused element is removed.
    /// </summary>
    public DomNode? ActiveElement { get; private set; }

    /// <summary>Whether the first match for a selector has keyboard focus.</summary>
    /// <param name="selector">The selector.</param>
    /// <returns>True when that element is <see cref="ActiveElement"/>.</returns>
    public bool IsFocused(string selector) => ReferenceEquals(Query(selector), ActiveElement) && ActiveElement is not null;

    /// <summary>
    /// Whether an element is a focusable area per the HTML Standard: a link or area with <c>href</c>, a button, select, textarea or non-hidden
    /// input, an element with <c>contenteditable</c>, the first <c>summary</c> of a <c>details</c>, or any element with an integer
    /// <c>tabindex</c>; and it is attached, not disabled, not <c>hidden</c>, not <c>inert</c> and not <c>display: none</c> inline (this document
    /// has no layout, so rendering is judged by those attributes and inline styles alone).
    /// </summary>
    /// <param name="n">The node.</param>
    /// <returns>Whether <c>focus()</c> on it would take effect.</returns>
    public static bool IsFocusable(DomNode n)
    {
        ArgumentNullException.ThrowIfNull(n);
        if (!n.IsElement || !IsAttached(n) || IsDisabled(n) || !IsRendered(n))
        {
            return false;
        }

        if (HasIntegerTabIndex(n))
        {
            return true;
        }

        if (n.IsSvg)
        {
            return false;
        }

        switch (n.Tag)
        {
            case "a" or "area":
                return n.GetAttribute("href") is not null;
            case "button" or "select" or "textarea":
                return true;
            case "input":
                return !string.Equals(n.GetAttribute("type"), "hidden", StringComparison.OrdinalIgnoreCase);
            case "summary":
                return n.Parent is { Tag: "details" } d && d.ElementChildren().FirstOrDefault(c => c.Tag == "summary") == n;
        }

        string? ce = n.GetAttribute("contenteditable");
        return ce is not null && (ce.Length == 0 || ce.Equals("true", StringComparison.OrdinalIgnoreCase) || ce.Equals("plaintext-only", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Moves focus to the first match, as <c>element.focus()</c> does: nothing happens when it is not focusable. Raises <c>blur</c>, <c>focusout</c>, <c>focus</c> and <c>focusin</c> to the listeners.</summary>
    /// <param name="selector">The selector.</param>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public void Focus(string selector)
    {
        DomNode n = Require(selector);
        Run(() => FocusRequested(n));
    }

    /// <summary>Removes focus from the first match if it has it, as <c>element.blur()</c> does; raises <c>blur</c> and <c>focusout</c>.</summary>
    /// <param name="selector">The selector.</param>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public void Blur(string selector)
    {
        DomNode n = Require(selector);
        Run(() =>
        {
            if (ReferenceEquals(n, ActiveElement))
            {
                MoveFocus(null);
            }
        });
    }

    /// <summary>
    /// Clicks the first match as a pointer would: focuses the nearest focusable ancestor-or-self, dispatches <c>click</c> and, unless a
    /// handler called <c>PreventDefault</c>, runs the activation behavior: a checkbox toggles (a radio button selects and unchecks the others of its
    /// group: same name and form owner) and sends
    /// <c>input</c> and <c>change</c>; a <c>label</c> focuses and clicks its control (the <c>for</c> element or its first labelable descendant);
    /// a submit button (a <c>button</c> with no, an unknown or the <c>submit</c> type, or an <c>input</c> of type <c>submit</c> or <c>image</c>)
    /// submits its form owner (the <c>form</c> attribute's element, else the ancestor <c>form</c>). Submitting checks the constraints of the
    /// form's controls unless the form has <c>novalidate</c> or the button <c>formnovalidate</c>: each invalid control gets <c>invalid</c> and
    /// nothing is submitted. Otherwise <c>submit</c> is dispatched at the form and, unless prevented, a form with <c>method="dialog"</c> closes
    /// its dialog. Nothing navigates. A reset button dispatches <c>reset</c> at its form owner and, unless prevented, puts the form's controls back
    /// to their defaults (the <c>value</c>, <c>checked</c> and <c>selected</c> attributes and a textarea's content) without <c>input</c> or
    /// <c>change</c> events. Checked constraints are <c>required</c>, the <c>email</c> and <c>url</c>
    /// types, <c>pattern</c>, <c>minlength</c> (on typed text) and <c>min</c>, <c>max</c> and <c>step</c> of number inputs.
    /// Disabled controls ignore it.
    /// </summary>
    /// <param name="selector">The selector.</param>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public void Click(string selector)
    {
        DomNode n = Require(selector);
        Run(() => ClickNode(n, pointer: true));
    }

    /// <summary>Types into a text control: sends <c>beforeinput</c>, and unless a handler prevents it sets the control's <c>value</c> property, then sends <c>input</c> (and <c>change</c> when <paramref name="commit"/>).</summary>
    /// <param name="selector">The selector.</param>
    /// <param name="value">The control's new value.</param>
    /// <param name="commit">Whether to also send <c>change</c>, as when the control loses focus.</param>
    public void Input(string selector, string value, bool commit = false)
    {
        DomNode n = Require(selector);
        if (IsDisabled(n))
        {
            return;
        }

        Run(() =>
        {
            var before = new InputEvent("beforeinput") { Target = n.Id, Value = value, InputType = "insertText", Data = value };
            Dispatch(n, before);
            if (before.DefaultPrevented)
            {
                return;
            }

            n.SetProp("value", value);
            n.UserEdited = true;
            Dispatch(n, new InputEvent("input") { Target = n.Id, Value = value, InputType = "insertText", Data = value });
            if (commit)
            {
                Dispatch(n, new InputEvent("change") { Target = n.Id, Value = value });
            }
        });
    }

    /// <summary>
    /// Presses and releases a key on the first match: <c>keydown</c> then <c>keyup</c>, then what the browser does unless a handler called
    /// <c>PreventDefault</c> on the event: Tab moves focus along the tab order (Shift+Tab backwards); Enter clicks a focused button, link with
    /// <c>href</c> or button-type input; Enter in a text-like field, checkbox or radio button of a form submits it implicitly: the form's first
    /// submit button is clicked (nothing happens when it is disabled), and a form without one is submitted only from its single text-like
    /// field. Space (<c>" "</c>) clicks a button, button-type input, checkbox or radio button on release.
    /// </summary>
    /// <param name="selector">The selector.</param>
    /// <param name="key">The key value, such as <c>"Enter"</c>, <c>"Tab"</c> or <c>" "</c>.</param>
    /// <param name="modifiers">The modifier keys held.</param>
    public void Press(string selector, string key, EventModifiers modifiers = EventModifiers.None)
    {
        DomNode n = Require(selector);
        Run(() => PressOn(n, key, modifiers));
    }

    /// <summary>Presses a key on the element that has focus (or on the root container when none has), as a person at the keyboard does. See <see cref="Press(string, string, EventModifiers)"/> for the default actions.</summary>
    /// <param name="key">The key value, such as <c>"Enter"</c>, <c>"Tab"</c> or <c>" "</c>.</param>
    /// <param name="modifiers">The modifier keys held.</param>
    public void Press(string key, EventModifiers modifiers = EventModifiers.None)
    {
        DomNode n = ActiveElement ?? Root;
        Run(() => PressOn(n, key, modifiers));
    }

    private void PressOn(DomNode n, string key, EventModifiers modifiers)
    {
        // A key does not activate an element that its own listeners took out of the document.
        bool wasAttached = IsAttached(n);
        var down = new KeyboardEvent("keydown") { Target = n.Id, Key = key, Code = key, Modifiers = modifiers };
        Dispatch(n, down);
        if (!down.DefaultPrevented)
        {
            if (key == "Tab")
            {
                MoveFocus(NextInTabOrder(ActiveElement ?? n, (modifiers & EventModifiers.Shift) != 0));
            }
            else if (key == "Enter" && IsEnterActivated(n) && (IsAttached(n) || !wasAttached))
            {
                ClickNode(n, pointer: false);
            }
            else if (key == "Enter" && IsAttached(n))
            {
                ImplicitSubmit(n);
            }
        }

        var up = new KeyboardEvent("keyup") { Target = n.Id, Key = key, Code = key, Modifiers = modifiers };
        Dispatch(n, up);
        if (!down.DefaultPrevented && !up.DefaultPrevented && (key == " " || key == "Space") && IsSpaceActivated(n) && (IsAttached(n) || !wasAttached))
        {
            ClickNode(n, pointer: false);
        }
    }

    private static bool IsButtonInput(DomNode n) =>
        n.Tag == "input" && n.GetAttribute("type")?.ToLowerInvariant() is "button" or "submit" or "reset" or "image";

    private static bool IsToggleInput(DomNode n) =>
        n.Tag == "input" && n.GetAttribute("type")?.ToLowerInvariant() is "checkbox" or "radio";

    private static bool IsEnterActivated(DomNode n) =>
        !n.IsSvg && (n.Tag == "button" || IsButtonInput(n) || (n.Tag == "a" && n.GetAttribute("href") is not null));

    private static bool IsSpaceActivated(DomNode n) => !n.IsSvg && (n.Tag == "button" || IsButtonInput(n) || IsToggleInput(n));

    private void ClickNode(DomNode n, bool pointer)
    {
        if (!n.IsElement || IsDisabled(n))
        {
            return;
        }

        if (pointer)
        {
            // Pressing the pointer focuses the nearest focusable ancestor-or-self; a click on plain content leaves focus alone.
            for (DomNode? f = n; f is not null; f = f.Parent)
            {
                if (IsFocusable(f))
                {
                    FocusRequested(f);
                    break;
                }
            }
        }

        // As in DOM dispatch, what the click activates is settled before any listener runs; its state (type, disabled, form, for)
        // is read afterwards, when the listeners' changes are in the document.
        DomNode? button = FormButtonFor(n);
        DomNode? label = pointer ? LabelFor(n) : null;

        // A checkbox or radio button changes before the click event, and changes back if the event is canceled.
        bool toggle = IsToggleInput(n);
        bool radio = toggle && InputType(n) == "radio";
        bool wasChecked = toggle && IsChecked(n);
        var groupWasChecked = new List<DomNode>();
        if (toggle)
        {
            bool now = radio || !wasChecked;
            n.SetProp("checked", now ? "true" : "false");
            if (radio)
            {
                groupWasChecked = UncheckRestOfGroup(n);
            }
        }

        var click = new MouseEvent("click") { Target = n.Id };
        Dispatch(n, click);
        if (click.DefaultPrevented)
        {
            if (toggle)
            {
                n.SetProp("checked", wasChecked ? "true" : "false");
                foreach (DomNode other in groupWasChecked)
                {
                    other.SetProp("checked", "true");
                }
            }

            return;
        }

        if (toggle)
        {
            // A radio button that was already checked has not changed, so browsers raise nothing.
            if (IsAttached(n) && !(radio && wasChecked))
            {
                bool now = IsChecked(n);
                Dispatch(n, new InputEvent("input") { Target = n.Id, Checked = now });
                Dispatch(n, new InputEvent("change") { Target = n.Id, Checked = now });
            }

            return;
        }

        if (button is not null)
        {
            if (!IsDisabled(button) && (IsSubmitButton(button) || IsResetButton(button)) && FormOwner(button) is { } form)
            {
                if (IsResetButton(button))
                {
                    Reset(form);
                }
                else
                {
                    Submit(form, button);
                }
            }

            return;
        }

        if (label is not null && LabeledControl(label) is { } control && !ReferenceEquals(control, n) && !IsDisabled(control))
        {
            // A label's activation behavior: the control is focused and receives a click of its own (HTML, "label" element).
            FocusRequested(control);
            ClickNode(control, pointer: false);
        }
    }

    /// <summary>The label whose activation a click on <paramref name="n"/> triggers: the nearest label ancestor-or-self, unless <paramref name="n"/> is itself interactive content inside it.</summary>
    private static DomNode? LabelFor(DomNode n)
    {
        for (DomNode? a = n; a is not null; a = a.Parent)
        {
            if (!ReferenceEquals(a, n) && IsInteractive(a) && a.Tag != "label")
            {
                return null;
            }

            if (a.Tag == "label" && !a.IsSvg)
            {
                return IsInteractive(n) && !ReferenceEquals(a, n) ? null : a;
            }
        }

        return null;
    }

    private static bool IsInteractive(DomNode n) =>
        !n.IsSvg && (n.Tag is "button" or "select" or "textarea" or "input" or "label" or "summary" || (n.Tag == "a" && n.GetAttribute("href") is not null));

    private DomNode? LabeledControl(DomNode label)
    {
        if (label.GetAttribute("for") is { } id)
        {
            if (!IsAttached(label))
            {
                return null;
            }

            DomNode? target = null;
            Walk(Root, x => target ??= x.IsElement && x.GetAttribute("id") == id ? x : null);
            return target is not null && IsLabelable(target) ? target : null;
        }

        DomNode? found = null;
        Walk(label, x => found ??= !ReferenceEquals(x, label) && x.IsElement && IsLabelable(x) ? x : null);
        return found;
    }

    private static bool IsLabelable(DomNode n) =>
        !n.IsSvg && (n.Tag is "button" or "meter" or "output" or "progress" or "select" or "textarea"
            || (n.Tag == "input" && !string.Equals(n.GetAttribute("type"), "hidden", StringComparison.OrdinalIgnoreCase)));

    private static bool IsAttached(DomNode n)
    {
        DomNode top = n;
        while (top.Parent is not null)
        {
            top = top.Parent;
        }

        return top.Id == ChangeSetProtocol.RootNode;
    }

    private static bool IsDisabled(DomNode n)
    {
        if (n.IsSvg || n.Tag is not ("button" or "input" or "select" or "textarea" or "fieldset" or "optgroup" or "option"))
        {
            return false;
        }

        if (n.GetAttribute("disabled") is not null)
        {
            return true;
        }

        for (DomNode? a = n.Parent; a is not null; a = a.Parent)
        {
            if (a.Tag == "fieldset" && a.GetAttribute("disabled") is not null)
            {
                // Descendants of the fieldset's first legend stay enabled.
                DomNode? legend = a.ElementChildren().FirstOrDefault(c => c.Tag == "legend");
                bool inLegend = false;
                for (DomNode? x = n; x is not null && !ReferenceEquals(x, a); x = x.Parent)
                {
                    inLegend |= ReferenceEquals(x, legend);
                }

                if (!inLegend)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsRendered(DomNode n)
    {
        for (DomNode? a = n; a is not null; a = a.Parent)
        {
            if (a.IsElement && (a.GetAttribute("hidden") is not null || a.GetAttribute("inert") is not null
                || a.Style.GetValueOrDefault("display") == "none" || (ReferenceEquals(a, n) && a.Style.GetValueOrDefault("visibility") is "hidden" or "collapse")))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasIntegerTabIndex(DomNode n) =>
        n.GetAttribute("tabindex") is { } t && int.TryParse(t.Trim(), System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out _);

    private static int TabIndexOf(DomNode n) =>
        HasIntegerTabIndex(n) ? int.Parse(n.GetAttribute("tabindex")!.Trim(), System.Globalization.CultureInfo.InvariantCulture) : 0;

    /// <summary>The elements Tab reaches inside <paramref name="scope"/> (not the scope itself): positive <c>tabindex</c> values ascending, then the rest in tree order; negative <c>tabindex</c> elements are focusable but left out.</summary>
    private static List<DomNode> TabOrder(DomNode scope)
    {
        var order = new List<DomNode>();
        Walk(scope, x =>
        {
            if (!ReferenceEquals(x, scope) && IsFocusable(x) && TabIndexOf(x) >= 0)
            {
                order.Add(x);
            }
        });
        return [.. order.Where(x => TabIndexOf(x) > 0).OrderBy(x => TabIndexOf(x)).Concat(order.Where(x => TabIndexOf(x) == 0))];
    }

    /// <summary>The next element in the sequential focus navigation order (HTML, "sequential focus navigation"); wraps around.</summary>
    private DomNode? NextInTabOrder(DomNode from, bool backwards)
    {
        List<DomNode> order = TabOrder(Root);
        if (order.Count == 0)
        {
            return null;
        }

        int at = order.IndexOf(from);
        if (at < 0)
        {
            // Start from where `from` sits in the document: the first tabbable at or after it, or before it going backwards.
            var all = new List<DomNode>();
            Walk(Root, x => all.Add(x));
            int pos = all.IndexOf(from);
            DomNode? pick = backwards
                ? order.LastOrDefault(x => all.IndexOf(x) < pos)
                : order.FirstOrDefault(x => all.IndexOf(x) > pos);
            return pick ?? (backwards ? order[^1] : order[0]);
        }

        return order[(at + (backwards ? order.Count - 1 : 1)) % order.Count];
    }

    /// <summary>The focusing steps: nothing for an element that is not a focusable area, else focus moves and events are queued.</summary>
    private void FocusRequested(DomNode n)
    {
        if (ReferenceEquals(n, ActiveElement) || !IsFocusable(n))
        {
            return;
        }

        MoveFocus(n);
    }

    private void MoveFocus(DomNode? target)
    {
        DomNode? old = ActiveElement;
        if (ReferenceEquals(old, target))
        {
            return;
        }

        ActiveElement = target;
        if (old is not null)
        {
            QueueFocusEvent(old, "blur", target);
            QueueFocusEvent(old, "focusout", target);
        }

        if (target is not null)
        {
            QueueFocusEvent(target, "focus", old);
            QueueFocusEvent(target, "focusin", old);
        }
    }

    private void QueueFocusEvent(DomNode node, string type, DomNode? related) =>
        _focusEvents.Add(() =>
        {
            if (Context is not null)
            {
                Dispatch(node, new FocusEvent(type) { Target = node.Id, RelatedTarget = related?.Id ?? 0 });
            }
        });

    /// <summary>Delivers the focus events queued while a change set or a helper moved focus; runs after the whole set is applied, so handlers see the final document.</summary>
    private void DrainFocusEvents()
    {
        while (_focusEvents.Count > 0)
        {
            Action[] events = [.. _focusEvents];
            _focusEvents.Clear();
            foreach (Action a in events)
            {
                a();
            }
        }
    }
}
