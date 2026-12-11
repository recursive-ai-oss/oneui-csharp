using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using OneRender.Style;
using RecursiveAI.OneHtml.Css;
using RecursiveAI.OneHtml.Selectors;
using PropertyInfo = RecursiveAI.OneHtml.Css.PropertyInfo;

// Writes the table of CSS properties a component's stylesheet may use: the properties the style engine computes (onerender), plus the
// shorthands the engine or the cascade expands, with the keyword list of every property whose grammar is only keywords.
// Usage: css-table <output .cs path>
if (args.Length != 1)
{
    Console.Error.WriteLine("usage: css-table <output.cs>");
    return 2;
}

Assembly render = typeof(StyleValidation).Assembly;
Type propsType = render.GetType("OneRender.Style.Properties", throwOnError: true)!;
string[] names = (string[])propsType.GetField("Names", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
Type shortType = render.GetType("OneRender.Style.ShorthandFallbacks", throwOnError: true)!;
string[] fallbackShorthands = (string[])shortType.GetField("Names", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

var longhands = new SortedSet<string>(names.Where(n => !n.StartsWith("--", StringComparison.Ordinal)), StringComparer.Ordinal);
var shorthands = new SortedSet<string>(fallbackShorthands, StringComparer.Ordinal);
foreach (PropertyInfo p in PropertyTable.All)
{
    if (p.IsShorthand && p.LegacyAliasOf is null && Shorthands.HasGrammar(p.Name))
    {
        shorthands.Add(p.Name);
    }
}

// SVG shapes take their paint properties (fill, stroke and friends) from the page's cascade. The engine does not compute them for HTML
// boxes, so they are not in Properties.Names; the SVG serializer lists the ones it carries from the cascade into the shape's style.
// Those are valid in a stylesheet when OneHtml's property table knows them (it validates their values).
string[] svgCascaded = (string[])render.GetType("OneRender.Tree.SvgSerializer", throwOnError: true)!
    .GetField("CascadedProperties", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
var svgAdded = new List<string>();
var svgUnknown = new List<string>();
foreach (string n in svgCascaded)
{
    if (longhands.Contains(n) || shorthands.Contains(n))
    {
        continue;
    }

    if (PropertyTable.TryGet(n, out _))
    {
        longhands.Add(n);
        svgAdded.Add(n);
    }
    else
    {
        svgUnknown.Add(n);
    }
}

// Properties onerender reads from the cascade by name, outside its computed-property list: scroll-target-group turns a list of links
// into scroll markers (CSS Overflow 5 section 3.5). OneHtml's table validates their values.
foreach (string n in new[] { "scroll-target-group" })
{
    if (!longhands.Contains(n) && PropertyTable.TryGet(n, out _))
    {
        longhands.Add(n);
        Console.WriteLine($"cascade-read property added: {n}");
    }
}

// Prefixed names onerender maps onto a computed property when it reads a declaration (OneRender's user-select documentation): they are
// valid wherever the standard name is, with the same values. OneHtml's table has no entry of its own for them.
var aliases = new Dictionary<string, string> { ["-webkit-user-select"] = "user-select", ["-webkit-app-region"] = "app-region" };
foreach ((string alias, string target) in aliases)
{
    if (longhands.Contains(target))
    {
        longhands.Add(alias);
    }
}

Console.WriteLine($"svg properties added: {string.Join(' ', svgAdded)}");
Console.WriteLine($"svg properties not in OneHtml's table (still rejected): {string.Join(' ', svgUnknown)}");

// A grammar counts as "keywords" when every term is a keyword or a numeric type, so that no identifier other than the listed keywords can be valid.
string[] numeric = ["<length>", "<percentage>", "<length-percentage>", "<number>", "<integer>", "<angle>", "<time>", "<flex>", "<ratio>", "<dimension>", "<resolution>"];
static List<string>? KeywordsOf(string syntax, string[] numeric)
{
    string t = Regex.Replace(syntax, "<([a-z-]+)[^>]*>", "<$1>");
    t = Regex.Replace(t, @"[\[\]?#+*,]|\{[0-9,]+\}", " ");
    var words = new List<string>();
    foreach (string term in t.Split([' ', '|', '&'], StringSplitOptions.RemoveEmptyEntries))
    {
        if (Regex.IsMatch(term, "^[a-z][a-z0-9-]*$"))
        {
            words.Add(term);
        }
        else if (!numeric.Contains(term))
        {
            return null;
        }
    }

    return words.Count > 0 ? words : null;
}

// Selectors. OneHtml's selector parser owns which pseudo-classes and pseudo-elements exist; every name is confirmed through its public
// SelectorList.IsValid so a stale table entry cannot slip in. Two cuts are ours: pseudo-classes that need a shadow tree, a view
// transition or timed text can never match in a component stylesheet, and a pseudo-element is listed only when onerender styles it
// (its box tree builds the generated boxes, ::marker, ::placeholder and the file button, and paints ::backdrop, the range parts,
// ::selection and the spelling and grammar underlines).
Type parserType = typeof(SelectorList).Assembly.GetType("RecursiveAI.OneHtml.Selectors.SelectorParser", throwOnError: true)!;
var simple = (System.Collections.IDictionary)parserType.GetField("s_simplePseudo", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
var parsedElements = (IEnumerable<string>)parserType.GetField("s_pseudoElements", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
string[] neverInComponents = ["host", "host-context", "has-slotted", "active-view-transition", "active-view-transition-type", "xr-overlay", "current", "past", "future", "target-before", "target-after", "target-current"];
var pseudoClasses = new SortedSet<string>(StringComparer.Ordinal);
foreach (string n in simple.Keys.Cast<string>())
{
    if (!neverInComponents.Contains(n) && SelectorList.IsValid("a:" + n))
    {
        pseudoClasses.Add(n);
    }
}

var functionalClasses = new SortedSet<string>(StringComparer.Ordinal);
foreach ((string name, string sample) in new[] { ("not", "a"), ("is", "a"), ("where", "a"), ("has", "a"), ("nth-child", "2n+1"), ("nth-last-child", "2"), ("nth-of-type", "odd"), ("nth-last-of-type", "even"), ("lang", "en"), ("dir", "ltr"), ("state", "x") })
{
    if (SelectorList.IsValid($"a:{name}({sample})"))
    {
        functionalClasses.Add(name);
    }
}

string[] stylable = ["before", "after", "first-line", "first-letter", "marker", "placeholder", "selection", "backdrop", "file-selector-button", "spelling-error", "grammar-error", "slider-thumb", "slider-track", "slider-fill", "scroll-marker", "scroll-marker-group"];
var parsedSet = new HashSet<string>(parsedElements, StringComparer.Ordinal);
var pseudoElements = new SortedSet<string>(StringComparer.Ordinal);
foreach (string n in stylable)
{
    if (!parsedSet.Contains(n) || !SelectorList.IsValid("a::" + n))
    {
        Console.Error.WriteLine($"pseudo-element ::{n} is no longer parsed by OneHtml; update the list in tools/css-table");
        return 1;
    }

    pseudoElements.Add(n);
}

// ::scroll-button() (CSS Overflow 5) is the one functional pseudo-element; its directions are OneHtml's, confirmed one by one.
string[] scrollDirections = ["up", "down", "left", "right", "block-start", "block-end", "inline-start", "inline-end", "prev", "next", "*"];
var scrollButtonDirections = new SortedSet<string>(StringComparer.Ordinal);
foreach (string d in scrollDirections)
{
    if (!SelectorList.IsValid($"a::scroll-button({d})"))
    {
        Console.Error.WriteLine($"::scroll-button({d}) is no longer parsed by OneHtml; update the list in tools/css-table");
        return 1;
    }

    scrollButtonDirections.Add(d);
}

if (SelectorList.IsValid("a::scroll-button(sideways)") || !SelectorList.IsValid("a::scroll-marker:target-current"))
{
    Console.Error.WriteLine("OneHtml's ::scroll-button() or ::scroll-marker:target-current rules changed; revisit tools/css-table");
    return 1;
}

static void Emit(StringBuilder sb, string name, IEnumerable<string> items) =>
    sb.Append("    public static readonly string[] ").Append(name).Append(" =\n    [\n        ").Append(string.Join(", ", items.Select(i => "\"" + i + "\""))).Append(",\n    ];\n\n");

var sb = new StringBuilder();
sb.Append("// <auto-generated>\n// Generated by tools/css-table. Do not edit; rerun the tool to refresh it.\n");
sb.Append($"// Longhands: the properties onerender {render.GetName().Version} computes, plus the SVG presentation properties its SVG renderer takes from the cascade. Shorthands: those onerender or OneHtml {typeof(PropertyTable).Assembly.GetName().Version} expand.\n");
sb.Append($"// Keyword lists: the specification grammar in OneHtml's property table (source {PropertyTable.SourceCommit[..10]}, {PropertyTable.SourceDate}), for properties whose grammar is only keywords.\n// </auto-generated>\n");
sb.Append("namespace OneUI.Generators.Css;\n\ninternal static partial class CssSupport\n{\n");
sb.Append("    public static readonly string[] Longhands =\n    [\n");
foreach (string n in longhands)
{
    sb.Append("        \"").Append(n).Append("\",\n");
}

sb.Append("    ];\n\n");
Emit(sb, "PseudoClasses", pseudoClasses);
Emit(sb, "FunctionalPseudoClasses", functionalClasses);
Emit(sb, "PseudoElements", pseudoElements);
Emit(sb, "ScrollButtonDirections", scrollButtonDirections);
sb.Append("    public static readonly string[] Shorthands =\n    [\n");
foreach (string n in shorthands)
{
    sb.Append("        \"").Append(n).Append("\",\n");
}

sb.Append("    ];\n\n    // property -> its keywords, separated by spaces\n    public static readonly (string Property, string Keywords)[] KeywordProperties =\n    [\n");
int kw = 0;
foreach (string n in longhands)
{
    string tableName = aliases.TryGetValue(n, out string? aliasOf) ? aliasOf : n;
    if (PropertyTable.TryGet(tableName, out PropertyInfo info) && info.Syntax is { } syn && KeywordsOf(syn, numeric) is { } words)
    {
        sb.Append("        (\"").Append(n).Append("\", \"").Append(string.Join(' ', words.Distinct())).Append("\"),\n");
        kw++;
    }
}

sb.Append("    ];\n}\n");
File.WriteAllText(args[0], sb.ToString());
Console.WriteLine($"pseudoClasses={pseudoClasses.Count} pseudoElements={pseudoElements.Count} longhands={longhands.Count} shorthands={shorthands.Count} keywordProperties={kw}");
return 0;
