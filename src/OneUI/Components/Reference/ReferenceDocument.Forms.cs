using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OneUI.Components.Reference;

// Form submission and reset after the HTML Standard: submit and reset buttons, the form owner, implicit submission and the constraint checks that can be made
// from the document alone.
public sealed partial class ReferenceDocument
{
    private static readonly Regex EmailAddress = new(
        @"^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*\z",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static string InputType(DomNode n) => n.GetAttribute("type")?.ToLowerInvariant() switch
    {
        { } t and ("hidden" or "search" or "tel" or "url" or "email" or "password" or "date" or "month" or "week" or "time" or "datetime-local"
            or "number" or "range" or "color" or "checkbox" or "radio" or "file" or "submit" or "image" or "reset" or "button") => t,
        _ => "text",
    };

    // The input types whose fields block implicit submission.
    private static bool IsTextLikeField(DomNode n) => n.Tag == "input" && !n.IsSvg
        && InputType(n) is "text" or "search" or "url" or "tel" or "email" or "password" or "date" or "month" or "week" or "time" or "datetime-local" or "number";

    private static bool IsSubmitButton(DomNode n)
    {
        if (n.IsSvg)
        {
            return false;
        }

        if (n.Tag == "input")
        {
            return InputType(n) is "submit" or "image";
        }

        return n.Tag == "button" && n.GetAttribute("type")?.ToLowerInvariant() switch
        {
            "submit" => true,
            "reset" or "button" => false,
            // The "auto" state: a command button, or a select's button, does not submit.
            _ => n.GetAttribute("command") is null && n.GetAttribute("commandfor") is null && n.Parent?.Tag != "select",
        };
    }

    private static bool IsResetButton(DomNode n) => !n.IsSvg
        && ((n.Tag == "input" && InputType(n) == "reset") || (n.Tag == "button" && string.Equals(n.GetAttribute("type"), "reset", StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// The button or input a click on <paramref name="n"/> activates: the node or an ancestor, unless other interactive content is nearer. Its
    /// type is not looked at, because a listener may change it before the activation runs.
    /// </summary>
    private static DomNode? FormButtonFor(DomNode n)
    {
        for (DomNode? a = n; a is not null; a = a.Parent)
        {
            if (IsInteractive(a))
            {
                return !a.IsSvg && a.Tag is "button" or "input" ? a : null;
            }
        }

        return null;
    }

    private DomNode? FormOwner(DomNode n)
    {
        if (n.GetAttribute("form") is { } id)
        {
            if (!IsAttached(n))
            {
                return null;
            }

            DomNode? named = null;
            Walk(Root, x => named ??= x.IsElement && x.GetAttribute("id") == id ? x : null);
            return named is { Tag: "form", IsSvg: false } ? named : null;
        }

        for (DomNode? a = n.Parent; a is not null; a = a.Parent)
        {
            if (a.Tag == "form" && !a.IsSvg)
            {
                return a;
            }
        }

        return null;
    }

    /// <summary>The elements owned by a form, in tree order.</summary>
    private List<DomNode> FormElements(DomNode form)
    {
        var owned = new List<DomNode>();
        Walk(Root, x =>
        {
            if (x.Tag is "button" or "input" or "select" or "textarea" && !x.IsSvg && ReferenceEquals(FormOwner(x), form))
            {
                owned.Add(x);
            }
        });
        return owned;
    }

    // A radio button group is the radio buttons of one tree with the same non-empty name and the same form owner.
    private List<DomNode> UncheckRestOfGroup(DomNode radio)
    {
        var cleared = new List<DomNode>();
        if (radio.GetAttribute("name") is not { Length: > 0 } name)
        {
            return cleared;
        }

        DomNode tree = radio;
        while (tree.Parent is not null)
        {
            tree = tree.Parent;
        }

        DomNode? form = FormOwner(radio);
        Walk(tree, x =>
        {
            if (!ReferenceEquals(x, radio) && x.Tag == "input" && !x.IsSvg && InputType(x) == "radio" && x.GetAttribute("name") == name
                && ReferenceEquals(FormOwner(x), form) && IsChecked(x))
            {
                x.SetProp("checked", "false");
                cleared.Add(x);
            }
        });
        return cleared;
    }

    private void Reset(DomNode form)
    {
        if (!IsAttached(form))
        {
            return;
        }

        var reset = new DomEvent("reset") { Target = form.Id };
        Dispatch(form, reset);
        if (reset.DefaultPrevented)
        {
            return;
        }

        foreach (DomNode control in FormElements(form))
        {
            RestoreDefault(control);
        }
    }

    // Only a property that was set can differ from the default; without one, readers already see the attributes.
    private void RestoreDefault(DomNode n)
    {
        n.UserEdited = false;
        if (n.Tag == "input" && InputType(n) is "checkbox" or "radio")
        {
            bool on = n.GetAttribute("checked") is not null;
            if (n.GetProperty("checked") is not null)
            {
                n.SetProp("checked", on ? "true" : "false");
            }

            if (on && InputType(n) == "radio")
            {
                UncheckRestOfGroup(n);
            }

            return;
        }

        if (n.GetProperty("value") is null)
        {
            return;
        }

        switch (n.Tag)
        {
            case "textarea":
                n.SetProp("value", n.TextContent);
                break;
            case "select":
                n.SetProp("value", DefaultOption(n, Options(n)) is { } option ? OptionValue(option) : "");
                break;
            case "input" when InputType(n) == "file":
                n.SetProp("value", "");
                break;
            // For these the value is the attribute itself, which a reset does not touch.
            case "input" when InputType(n) is not ("hidden" or "submit" or "image" or "reset" or "button"):
                n.SetProp("value", n.GetAttribute("value") ?? "");
                break;
        }
    }

    private void ImplicitSubmit(DomNode field)
    {
        if (field.Tag != "input" || field.IsSvg || !(IsTextLikeField(field) || IsToggleInput(field)) || IsDisabled(field) || FormOwner(field) is not { } form)
        {
            return;
        }

        List<DomNode> owned = FormElements(form);
        if (owned.FirstOrDefault(IsSubmitButton) is { } button)
        {
            ClickNode(button, pointer: false);
        }
        else if (IsTextLikeField(field) && owned.Count(IsTextLikeField) == 1)
        {
            Submit(form, null);
        }
    }

    private void Submit(DomNode form, DomNode? submitter)
    {
        if (!IsAttached(form))
        {
            return;
        }

        if (form.GetAttribute("novalidate") is null && submitter?.GetAttribute("formnovalidate") is null)
        {
            List<DomNode> owned = FormElements(form);
            List<DomNode> invalid = [.. owned.Where(c => IsInvalid(c, owned))];
            foreach (DomNode c in invalid)
            {
                Dispatch(c, new DomEvent("invalid") { Target = c.Id });
            }

            if (invalid.Count > 0)
            {
                return;
            }
        }

        var submit = new DomEvent("submit") { Target = form.Id };
        Dispatch(form, submit);
        string? method = submitter?.GetAttribute("formmethod") ?? form.GetAttribute("method");
        if (submit.DefaultPrevented || !string.Equals(method, "dialog", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        for (DomNode? a = form.Parent; a is not null; a = a.Parent)
        {
            if (IsDialog(a))
            {
                CloseDialogRequested(a, submitter?.GetAttribute("value"));
                return;
            }
        }
    }

    private static bool IsChecked(DomNode n) =>
        n.GetProperty("checked") is { } now ? now == "true" : n.GetAttribute("checked") is not null;

    // Whether a control is a candidate for constraint validation and does not satisfy its constraints.
    private static bool IsInvalid(DomNode n, List<DomNode> formElements)
    {
        if (n.Tag == "button" || IsDisabled(n) || (n.Tag != "select" && n.GetAttribute("readonly") is not null))
        {
            return false;
        }

        for (DomNode? a = n.Parent; a is not null; a = a.Parent)
        {
            if (a.Tag == "datalist")
            {
                return false;
            }
        }

        bool required = n.GetAttribute("required") is not null;
        if (n.Tag == "select")
        {
            return required && IsMissingSelection(n);
        }

        if (n.Tag == "textarea")
        {
            string content = n.GetProperty("value") ?? n.TextContent;
            return content.Length == 0 ? required : IsTooShort(n, content);
        }

        string type = InputType(n);
        switch (type)
        {
            case "hidden" or "submit" or "image" or "reset" or "button" or "range" or "color":
                return false;
            case "checkbox":
                return required && !IsChecked(n);
            case "radio":
                string? name = n.GetAttribute("name");
                List<DomNode> group = string.IsNullOrEmpty(name)
                    ? [n]
                    : [.. formElements.Where(x => x.Tag == "input" && InputType(x) == "radio" && x.GetAttribute("name") == name)];
                return group.Any(x => x.GetAttribute("required") is not null) && !group.Any(IsChecked);
        }

        string value = n.GetProperty("value") ?? n.GetAttribute("value") ?? "";
        if (type is "email" or "url")
        {
            value = value.Trim();
        }

        if (type == "number")
        {
            if (!TryNumber(value, out double number))
            {
                return required;
            }

            bool hasMin = TryNumber(n.GetAttribute("min"), out double min);
            if ((hasMin && number < min) || (TryNumber(n.GetAttribute("max"), out double max) && number > max))
            {
                return true;
            }

            if (string.Equals(n.GetAttribute("step"), "any", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            double step = TryNumber(n.GetAttribute("step"), out double s) && s > 0 ? s : 1;
            double stepBase = hasMin ? min : TryNumber(n.GetAttribute("value"), out double initial) ? initial : 0;
            double steps = (number - stepBase) / step;
            return Math.Abs(steps - Math.Round(steps)) > 1e-7;
        }

        if (value.Length == 0)
        {
            return required;
        }

        if (type is "date" or "month" or "week" or "time" or "datetime-local")
        {
            return false;
        }

        bool many = type == "email" && n.GetAttribute("multiple") is not null;
        string[] parts = many ? [.. value.Split(',').Select(p => p.Trim())] : [value];
        if ((type == "email" && !parts.All(EmailAddress.IsMatch))
            || (type == "url" && !(Uri.TryCreate(value, UriKind.Absolute, out _) && value.Contains(':', StringComparison.Ordinal) && char.IsAsciiLetter(value[0]))))
        {
            return true;
        }

        return IsTooShort(n, value) || (n.GetAttribute("pattern") is { } pattern && !parts.All(p => MatchesPattern(pattern, p)));
    }

    private static bool IsTooShort(DomNode n, string value) =>
        n.UserEdited && int.TryParse(n.GetAttribute("minlength"), NumberStyles.None, CultureInfo.InvariantCulture, out int min) && value.Length < min;

    private static bool TryNumber(string? text, out double number) =>
        double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out number)
        && double.IsFinite(number);

    // As the attribute does, the pattern has to match the whole value and is ignored when it is not a regular expression.
    private static bool MatchesPattern(string pattern, string value)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.CultureInvariant);
            return Regex.IsMatch(value, "^(?:" + pattern + @")\z", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    private static List<DomNode> Options(DomNode select)
    {
        var options = new List<DomNode>();
        Walk(select, x =>
        {
            if (x.Tag == "option")
            {
                options.Add(x);
            }
        });
        return options;
    }

    private static string OptionValue(DomNode option) =>
        option.GetAttribute("value") ?? string.Join(' ', option.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static bool ShowsOneOption(DomNode select) => select.GetAttribute("multiple") is null
        && (!int.TryParse(select.GetAttribute("size"), NumberStyles.None, CultureInfo.InvariantCulture, out int size) || size <= 1);

    // The option selected before anyone chooses: the last one marked selected, else the first enabled one of a drop-down.
    private static DomNode? DefaultOption(DomNode select, List<DomNode> options) =>
        options.LastOrDefault(o => o.GetAttribute("selected") is not null) ?? (ShowsOneOption(select) ? options.FirstOrDefault(o => !IsDisabled(o)) : null);

    // A required select is missing a value when nothing is selected, or only its placeholder option (HTML, "placeholder label option").
    private static bool IsMissingSelection(DomNode select)
    {
        List<DomNode> options = Options(select);
        DomNode? chosen = select.GetProperty("value") is { } now ? options.FirstOrDefault(o => OptionValue(o) == now) : DefaultOption(select, options);
        return chosen is null || (ShowsOneOption(select) && ReferenceEquals(chosen, options[0]) && ReferenceEquals(chosen.Parent, select) && OptionValue(chosen).Length == 0);
    }
}
