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
// Differential check of the generator's value matcher against the engine: css-table --diff <css files or folders...>
// Every "property: value" found in those files is asked of the engine (the CSS.supports condition) and of the matcher.
// A declaration the engine accepts and the matcher rejects is a false rejection and must be zero; the other way round is a gap.
if (args.Length >= 2 && args[0] == "--diff")
{
    var files = new List<string>();
    foreach (string a in args.Skip(1))
    {
        if (Directory.Exists(a))
        {
            files.AddRange(Directory.EnumerateFiles(a, "*.css", SearchOption.AllDirectories));
            files.AddRange(Directory.EnumerateFiles(a, "*.html", SearchOption.AllDirectories));
        }
        else
        {
            files.Add(a);
        }
    }

    var seen = new HashSet<string>(StringComparer.Ordinal);
    int total = 0, falseRejects = 0, gaps = 0, agree = 0, unknown = 0;
    var decl = new Regex(@"(?<![\w-])(?<p>-?-?[a-z][a-z0-9-]*)\s*:\s*(?<v>[^;{}<>""]{1,200}?)\s*(?:;|\}|$|!important)", RegexOptions.IgnoreCase | RegexOptions.Multiline);
    foreach (string f in files)
    {
        string text = File.ReadAllText(f);
        foreach (Match m in decl.Matches(text))
        {
            string prop = m.Groups["p"].Value.ToLowerInvariant();
            string value = m.Groups["v"].Value.Trim();
            if (prop.StartsWith("--", StringComparison.Ordinal) || value.Length == 0 || !PropertyTable.TryGet(prop, out _) || !seen.Add(prop + ":" + value))
            {
                continue;
            }

            if (value.Contains("var(") || value.Contains("env(") || value.Contains('\n'))
            {
                continue;
            }

            total++;
            bool engine = SupportsCondition.Parse($"({prop}: {value})").Evaluate();
            OneUI.Generators.Css.CssOutcome mine = OneUI.Generators.Css.CssValueSyntax.CheckProperty(prop, value);
            bool mineAccepts = mine != OneUI.Generators.Css.CssOutcome.NoMatch;
            if (mine == OneUI.Generators.Css.CssOutcome.Unknown)
            {
                unknown++;
            }

            if (engine && !mineAccepts)
            {
                falseRejects++;
                Console.WriteLine($"FALSE REJECT {prop}: {value}   [{f}]");
            }
            else if (!engine && mineAccepts)
            {
                gaps++;
                if (gaps <= 60)
                {
                    Console.WriteLine($"gap (engine rejects, matcher accepts{(mine == OneUI.Generators.Css.CssOutcome.Unknown ? ", unknown" : "")}) {prop}: {value}");
                }
            }
            else
            {
                agree++;
            }
        }
    }

    // Probe values for every property: its own keywords (and a misspelling of each) with the usual value shapes.
    string[] shapes = ["0", "1", "1.5", "-1", "10px", "-10px", "50%", "1em", "2s", "45deg", "1fr", "red", "#fff", "#xyz", "rgb(1 2 3)", "calc(1px + 2px)", "min(1px, 2px)", "url(a.png)", "\"s\"", "banana", "10pxx", "auto", "none", "10px 20px", "1 2", "10px 20px 30px", "red blue", "1px solid red", "linear-gradient(red, blue)", "10px / 20px", "a, b", "1px, 2px", "1 / 2", "center", "left top", "span 2", "[a] 1fr", "repeat(2, 1fr)", "inset 0 0 1px red", "translate(1px)", "blur(2px)", "'a'", "-webkit-box", "hand", "stretch", "sticky", "flex", "space-between", "inline-flex", "fit-content(10px)"];
    foreach (PropertyInfo info in PropertyTable.All)
    {
        string prop = info.Name;
        if (prop.StartsWith("-", StringComparison.Ordinal))
        {
            continue;
        }

        // Some properties the engine takes any value for (it has no check for them); the matcher's stricter answer there is the specification's.
        bool lenient = SupportsCondition.Parse($"({prop}: zz-banana 10pxx)").Evaluate();
        var probes = new List<string>(shapes);
        if (OneUI.Generators.Css.CssValueSyntax.DefinitionOf(prop) is not null)
        {
            foreach (string k in OneUI.Generators.Css.CssValueSyntax.KeywordsOf(prop).Take(40))
            {
                probes.Add(k);
                probes.Add(k + "x");
                probes.Add(k + " " + k);
                probes.Add(k + " 10px");
                probes.Add("10px " + k);
            }
        }

        foreach (string value in probes)
        {
            if (!seen.Add(prop + ":" + value))
            {
                continue;
            }

            total++;
            bool engine = SupportsCondition.Parse($"({prop}: {value})").Evaluate();
            OneUI.Generators.Css.CssOutcome mine = OneUI.Generators.Css.CssValueSyntax.CheckProperty(prop, value);
            bool mineAccepts = mine != OneUI.Generators.Css.CssOutcome.NoMatch;
            if (mine == OneUI.Generators.Css.CssOutcome.Unknown)
            {
                unknown++;
            }

            if (engine && !mineAccepts && lenient)
            {
                agree++;
            }
            else if (engine && !mineAccepts)
            {
                falseRejects++;
                if (falseRejects <= 400)
                {
                    Console.WriteLine($"FALSE REJECT {prop}: {value}");
                }
            }
            else if (!engine && mineAccepts)
            {
                gaps++;
                if (gaps <= 100000)
                {
                    Console.WriteLine($"gap{(mine == OneUI.Generators.Css.CssOutcome.Unknown ? " (undecided)" : "")} {prop}: {value}");
                }
            }
            else
            {
                agree++;
            }
        }
    }

    Console.WriteLine($"declarations={total} agree={agree} falseRejects={falseRejects} gaps={gaps} (matcher undecided on {unknown})");
    return falseRejects == 0 ? 0 : 1;
}

if (args.Length is < 1 or > 2)
{
    Console.Error.WriteLine("usage: css-table <output.cs> [<css-properties.md>]");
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

// Flow-relative (logical) longhands: onerender resolves each to its physical partner under the element's writing mode and direction
// (CSS Logical Properties 1, CSS Cascade 5 section 6.4), so they are not in its computed-property list, yet they are drawn.
// OneHtml's table marks them; the shorthands among them are already covered above through their grammar.
// Only those whose physical partner (in every writing mode) is a property onerender computes are kept: a flow-relative name for a
// property the engine does not draw would pass here and do nothing.
Assembly htmlAsm = typeof(PropertyTable).Assembly;
Type idsType = htmlAsm.GetType("RecursiveAI.OneHtml.Css.PropertyIds", throwOnError: true)!;
Type mapType = htmlAsm.GetType("RecursiveAI.OneHtml.Css.LogicalMap", throwOnError: true)!;
MethodInfo physicalOf = mapType.GetMethod("Physical", BindingFlags.Public | BindingFlags.Static)!;
Array infos = (Array)idsType.GetField("Info", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
var logicalAdded = new List<string>();
var logicalSkipped = new List<string>();
for (int id = 0; id < infos.Length; id++)
{
    PropertyInfo p = (PropertyInfo)infos.GetValue(id)!;
    if (!p.IsLogical || p.IsShorthand || p.LegacyAliasOf is not null || p.Name.StartsWith("-", StringComparison.Ordinal) || longhands.Contains(p.Name))
    {
        continue;
    }

    bool drawn = true;
    for (int mode = 0; mode < 10; mode++)
    {
        int phys = (int)physicalOf.Invoke(null, [id, mode])!;
        drawn &= phys >= 0 && longhands.Contains(((PropertyInfo)infos.GetValue(phys)!).Name);
    }

    if (drawn)
    {
        longhands.Add(p.Name);
        logicalAdded.Add(p.Name);
    }
    else
    {
        logicalSkipped.Add(p.Name);
    }
}

Console.WriteLine($"logical properties not drawn by the engine (still rejected): {string.Join(' ', logicalSkipped)}");
Console.WriteLine($"logical properties added: {string.Join(' ', logicalAdded)}");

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
// into scroll markers (CSS Overflow 5 section 3.5), and container-name picks the container an @container rule asks (CSS Conditional 5). OneHtml's table validates their values.
foreach (string n in new[] { "scroll-target-group", "container-name" })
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

// ---- value grammar: what the generator checks a declaration's value against ----
// Every table entry's value definition (CSS Values 4 syntax), with OneHtml's hand-written overrides applied, the named types the matcher
// defines in terms of the grammar, the units, and the colour names. The generator carries its own matcher (netstandard2.0, no engine
// reference); this is the data it needs so that what builds is what the engine accepts.
Assembly html = typeof(PropertyTable).Assembly;
Type grammarType = html.GetType("RecursiveAI.OneHtml.Css.ValueGrammar", throwOnError: true)!;
static Dictionary<string, string> ReadMap(Type t, string field) =>
    new((Dictionary<string, string>)t.GetField(field, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!, StringComparer.Ordinal);
Dictionary<string, string> named = ReadMap(grammarType, "Named");
foreach ((string k, string v) in ReadMap(grammarType, "Extra"))
{
    named[k] = v;
}

foreach ((string k, string v) in CssTable.ExtraTypes.All)
{
    named.TryAdd(k, v);
}

// onerender still accepts the legacy cursor name "hand" (its user-select and cursor documentation), which the specification's list lacks.
named["cursor-keyword"] += " | hand";

Dictionary<string, string> overrides = ReadMap(grammarType, "Properties");
var syntaxes = new SortedDictionary<string, string>(StringComparer.Ordinal);
foreach (PropertyInfo p in PropertyTable.All)
{
    PropertyInfo target = PropertyTable.ResolveAlias(p);
    string? syn = CssTable.ExtraTypes.Properties.TryGetValue(target.Name, out string? mine) ? mine : overrides.TryGetValue(target.Name, out string? o) ? o : target.Syntax;
    if (!string.IsNullOrEmpty(syn))
    {
        syntaxes[p.Name] = syn;
    }
}

foreach ((string alias, string target) in aliases)
{
    if (syntaxes.TryGetValue(target, out string? syn))
    {
        syntaxes[alias] = syn;
    }
}

Type colorType = html.GetType("RecursiveAI.OneHtml.Css.CssColorParser", throwOnError: true)!;
var systemColors = ((IEnumerable<KeyValuePair<string, int>>)colorType.GetField("System", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!).Select(kv => kv.Key.ToLowerInvariant()).OrderBy(x => x, StringComparer.Ordinal).ToList();
Type namedColorType = html.GetType("RecursiveAI.OneHtml.Css.NamedColorData", throwOnError: true)!;
var colorNames = new List<string>();
foreach (object? item in (System.Collections.IEnumerable)namedColorType.GetField("All")!.GetValue(null)!)
{
    colorNames.Add((string)((System.Runtime.CompilerServices.ITuple)item!)[0]!);
}

var units = new SortedDictionary<string, string>(StringComparer.Ordinal);
foreach (CssUnit u in Enum.GetValues<CssUnit>())
{
    if (u is CssUnit.None or CssUnit.Percent)
    {
        continue;
    }

    units[CssUnits.GetName(u).ToLowerInvariant()] = CssUnits.GetDimension(u).ToString();
}

static string Lit(string s)
{
    var b = new StringBuilder("\"");
    foreach (char c in s)
    {
        if (c == '"' || c == '\\')
        {
            b.Append('\\').Append(c);
        }
        else if (c < ' ' || c > '~')
        {
            b.Append("\\u").Append(((int)c).ToString("X4"));
        }
        else
        {
            b.Append(c);
        }
    }

    return b.Append('"').ToString();
}

var g = new StringBuilder();
g.Append("// <auto-generated>\n// Generated by tools/css-table. Do not edit; rerun the tool to refresh it.\n");
g.Append($"// Value definitions from OneHtml {html.GetName().Version}'s property table (source {PropertyTable.SourceCommit[..10]}, {PropertyTable.SourceDate}) and its matcher's own type definitions.\n// </auto-generated>\n");
g.Append("namespace OneUI.Generators.Css;\n\ninternal static partial class CssGrammar\n{\n");
g.Append("    // property -> value definition\n    public static readonly (string Property, string Syntax)[] Properties =\n    [\n");
foreach ((string k, string v) in syntaxes)
{
    g.Append("        (").Append(Lit(k)).Append(", ").Append(Lit(v)).Append("),\n");
}

g.Append("    ];\n\n    // type name -> value definition, for the types the matcher defines in terms of the grammar\n    public static readonly (string Name, string Syntax)[] Types =\n    [\n");
foreach ((string k, string v) in named.OrderBy(x => x.Key, StringComparer.Ordinal))
{
    g.Append("        (").Append(Lit(k)).Append(", ").Append(Lit(v)).Append("),\n");
}

g.Append("    ];\n\n    // unit -> dimension (Length, Angle, Time, Frequency, Resolution, Flex)\n    public static readonly (string Unit, string Dimension)[] Units =\n    [\n");
foreach ((string k, string v) in units)
{
    g.Append("        (").Append(Lit(k)).Append(", ").Append(Lit(v)).Append("),\n");
}

g.Append("    ];\n\n");
g.Append("    public static readonly string[] ColorNames =\n    [\n        ").Append(string.Join(", ", colorNames.Select(Lit))).Append(",\n    ];\n\n");
g.Append("    public static readonly string[] SystemColors =\n    [\n        ").Append(string.Join(", ", systemColors.Select(Lit))).Append(",\n    ];\n}\n");
File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0]))!, "CssGrammar.g.cs"), g.ToString());
if (args.Length == 2)
{
    var md = new StringBuilder();
    md.Append("# CSS properties a component stylesheet accepts\n\n");
    md.Append("Generated by `tools/css-table` from the pinned engine; do not edit. `docs/css-support.md` says how they are checked.\n\n");
    md.Append($"## Longhands ({longhands.Count})\n\n").Append(string.Join(", ", longhands.Select(n => "`" + n + "`"))).Append("\n\n");
    md.Append($"## Shorthands ({shorthands.Count})\n\n").Append(string.Join(", ", shorthands.Select(n => "`" + n + "`"))).Append("\n\n");
    md.Append("Custom properties (`--name`) are accepted with any value.\n");
    File.WriteAllText(args[1], md.ToString());
}

Console.WriteLine($"grammar: properties={syntaxes.Count} types={named.Count} units={units.Count} colors={colorNames.Count}+{systemColors.Count}");
Console.WriteLine($"pseudoClasses={pseudoClasses.Count} pseudoElements={pseudoElements.Count} longhands={longhands.Count} shorthands={shorthands.Count} keywordProperties={kw}");
return 0;
