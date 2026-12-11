using System.ComponentModel;
using OneUI.Components;
using Component = OneUI.Components.Component;
using OneUI.HotReload;

namespace OneUI.GeneratorSupport;

/// <summary>
/// What the markup compiler writes into a development build for one component: its template's expressions, handlers and child
/// components, each by the text it was written with. A changed template is put together from entries whose text it still contains.
/// </summary>
/// <remarks>
/// For generated code, not a stable authoring API: it can change in any release. Entries are keyed by a context string (the names of the
/// list-row variables in scope, outermost first, each as <c>item|index</c>, joined by <c>;</c>) and the source text, because the same
/// text can mean different things inside a list row.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class HotTable
{
    internal readonly record struct Slotted<T>(T Run, ulong Deps);

    private readonly Dictionary<string, Slotted<Func<object?[], object?>>> _values = [];
    private readonly Dictionary<string, Slotted<Func<object?[], bool>>> _flags = [];
    private readonly Dictionary<string, (ulong Deps, EachBridge Bridge)> _each = [];
    private readonly Dictionary<string, Func<object?[], object?>> _keys = [];
    private readonly Dictionary<string, Action<object?[], DomEvent>> _handlers = [];
    private readonly Dictionary<string, Action<object?[], string>> _stringSetters = [];
    private readonly Dictionary<string, Action<object?[], bool>> _boolSetters = [];
    private readonly Dictionary<string, Slotted<Action<object?[], Component>>> _params = [];
    private readonly Dictionary<string, Func<Component, string, bool>> _literals = [];
    private readonly Dictionary<string, HotComponent> _components = [];

    /// <summary>The template file the build read, as the compiler saw its path.</summary>
    public string? SourceFile { get; set; }

    /// <summary>The attribute that scopes the component's stylesheet to its elements, or <see langword="null"/>.</summary>
    public string? ScopeAttribute { get; set; }

    internal bool IsEmpty => _values.Count + _flags.Count + _each.Count + _handlers.Count + _components.Count == 0 && SourceFile is null;

    /// <summary>Adds a value expression (text, attribute, style, <c>ref</c> and bound value).</summary>
    /// <param name="context">The row-variable context.</param>
    /// <param name="text">The expression as written.</param>
    /// <param name="deps">The state it reads.</param>
    /// <param name="get">Evaluates it, given the enclosing list rows.</param>
    public void Value(string context, string text, ulong deps, Func<object?[], object?> get) => _values.TryAdd(context + "\u0001" + text, new(get, deps));

    /// <summary>Adds a condition (<c>if</c>, <c>class:</c>, a boolean attribute, a checked binding).</summary>
    /// <param name="context">The row-variable context.</param>
    /// <param name="text">The expression as written.</param>
    /// <param name="deps">The state it reads.</param>
    /// <param name="get">Evaluates it, given the enclosing list rows.</param>
    public void Flag(string context, string text, ulong deps, Func<object?[], bool> get) => _flags.TryAdd(context + "\u0001" + text, new(get, deps));

    /// <summary>Adds the sequence of a keyed list.</summary>
    /// <param name="context">The row-variable context outside the list.</param>
    /// <param name="text">The sequence expression as written.</param>
    /// <param name="deps">The state it reads.</param>
    /// <param name="bridge">Builds the list for the sequence's item type.</param>
    public void Each(string context, string text, ulong deps, EachBridge bridge) => _each.TryAdd(context + "\u0001" + text, (deps, bridge));

    /// <summary>Adds the key expression of a keyed list.</summary>
    /// <param name="context">The row-variable context inside the list.</param>
    /// <param name="text">The key expression as written.</param>
    /// <param name="get">Evaluates it, given the enclosing rows and a row for the item last.</param>
    public void Key(string context, string text, Func<object?[], object?> get) => _keys.TryAdd(context + "\u0001" + text, get);

    /// <summary>Adds an event handler.</summary>
    /// <param name="context">The row-variable context.</param>
    /// <param name="type">The DOM event type.</param>
    /// <param name="text"><c>m:Name</c> for a method, <c>s:code</c> for an expression in braces.</param>
    /// <param name="run">Runs the handler.</param>
    public void Handler(string context, string type, string text, Action<object?[], DomEvent> run) => _handlers.TryAdd(context + "\u0001" + type + "\u0001" + text, run);

    /// <summary>Adds the setter of a <c>bind:value</c> target.</summary>
    /// <param name="context">The row-variable context.</param>
    /// <param name="text">The target as written.</param>
    /// <param name="set">Assigns it.</param>
    public void SetString(string context, string text, Action<object?[], string> set) => _stringSetters.TryAdd(context + "\u0001" + text, set);

    /// <summary>Adds the setter of a <c>bind:checked</c> target.</summary>
    /// <param name="context">The row-variable context.</param>
    /// <param name="text">The target as written.</param>
    /// <param name="set">Assigns it.</param>
    public void SetBool(string context, string text, Action<object?[], bool> set) => _boolSetters.TryAdd(context + "\u0001" + text, set);

    /// <summary>Adds a parameter given an expression.</summary>
    /// <param name="context">The row-variable context.</param>
    /// <param name="tag">The child component's tag.</param>
    /// <param name="name">The parameter name.</param>
    /// <param name="text">The expression as written.</param>
    /// <param name="deps">The state it reads.</param>
    /// <param name="set">Assigns the parameter on the child.</param>
    public void Param(string context, string tag, string name, string text, ulong deps, Action<object?[], Component> set) =>
        _params.TryAdd(context + "\u0001" + tag + "\u0001" + name + "\u0001" + text, new(set, deps));

    /// <summary>Adds the parser of a parameter's literal value.</summary>
    /// <param name="tag">The child component's tag.</param>
    /// <param name="name">The parameter name.</param>
    /// <param name="parse">Parses the text and assigns the parameter; false when the text does not fit the type.</param>
    public void ParamLiteral(string tag, string name, Func<Component, string, bool> parse) => _literals.TryAdd(tag + "\u0001" + name, parse);

    /// <summary>Adds a child component the template uses.</summary>
    /// <param name="tag">The tag.</param>
    /// <param name="type">The component class.</param>
    /// <param name="create">Creates an instance.</param>
    /// <param name="parameters">The parameter names.</param>
    /// <param name="required">The parameters a parent must set.</param>
    /// <param name="slots">The slot names its template declares, or <see langword="null"/> for a hand-written component.</param>
    public void ChildComponent(string tag, Type type, Func<Component> create, string[] parameters, string[] required, string[]? slots) =>
        _components.TryAdd(tag, new HotComponent(type, create, parameters, required, slots, null));

    /// <summary>Adds a child component the template uses, with the element its template marks with <c>forward-attrs</c>.</summary>
    /// <param name="tag">The tag.</param>
    /// <param name="type">The component class.</param>
    /// <param name="create">Creates an instance.</param>
    /// <param name="parameters">The parameter names.</param>
    /// <param name="required">The parameters a parent must set.</param>
    /// <param name="slots">The slot names its template declares, or <see langword="null"/> for a hand-written component.</param>
    /// <param name="forwardTag">The tag of the element that receives the attributes the tag carries beyond its parameters, or <see langword="null"/> when there is none.</param>
    public void ChildComponent(string tag, Type type, Func<Component> create, string[] parameters, string[] required, string[]? slots, string? forwardTag) =>
        _components.TryAdd(tag, new HotComponent(type, create, parameters, required, slots, forwardTag));

    internal bool TryValue(string context, string text, out Slotted<Func<object?[], object?>> e) => _values.TryGetValue(context + "\u0001" + text, out e);

    internal bool TryFlag(string context, string text, out Slotted<Func<object?[], bool>> e) => _flags.TryGetValue(context + "\u0001" + text, out e);

    internal bool TryEach(string context, string text, out (ulong Deps, EachBridge Bridge) e) => _each.TryGetValue(context + "\u0001" + text, out e);

    internal bool TryKey(string context, string text, out Func<object?[], object?>? e) => _keys.TryGetValue(context + "\u0001" + text, out e);

    internal bool TryHandler(string context, string type, string text, out Action<object?[], DomEvent>? e) => _handlers.TryGetValue(context + "\u0001" + type + "\u0001" + text, out e);

    internal bool TrySetString(string context, string text, out Action<object?[], string>? e) => _stringSetters.TryGetValue(context + "\u0001" + text, out e);

    internal bool TrySetBool(string context, string text, out Action<object?[], bool>? e) => _boolSetters.TryGetValue(context + "\u0001" + text, out e);

    internal bool TryParam(string context, string tag, string name, string text, out Slotted<Action<object?[], Component>> e) =>
        _params.TryGetValue(context + "\u0001" + tag + "\u0001" + name + "\u0001" + text, out e);

    internal bool TryLiteral(string tag, string name, out Func<Component, string, bool>? e) => _literals.TryGetValue(tag + "\u0001" + name, out e);

    internal bool TryComponent(string tag, out HotComponent? e) => _components.TryGetValue(tag, out e);
}

internal sealed record HotComponent(Type Type, Func<Component> Create, string[] Parameters, string[] Required, string[]? Slots, string? ForwardTag);

/// <summary>Builds one keyed list for a sequence whose item type the markup compiler knew. For generated code.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class EachBridge
{
    internal abstract void Run(Scope scope, int parent, int before, ulong deps, object?[] rows, Func<object?[], object?> key, HotRow body);
}

internal delegate void HotRow(object?[] rows, Scope scope, int parent, int before);

/// <summary>Builds one keyed list over <typeparamref name="T"/>. For generated code.</summary>
/// <typeparam name="T">The item type.</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class EachBridge<T> : EachBridge
{
    private readonly Func<object?[], IEnumerable<T>> _items;

    /// <summary>Creates the bridge.</summary>
    /// <param name="items">Evaluates the sequence, given the enclosing rows.</param>
    public EachBridge(Func<object?[], IEnumerable<T>> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _items = items;
    }

    internal override void Run(Scope scope, int parent, int before, ulong deps, object?[] rows, Func<object?[], object?> key, HotRow body) =>
        scope.Each<T, object>(
            parent,
            before,
            deps,
            () => _items(rows),
            item => key([.. rows, new Row<T>(scope, item, 0)]) ?? "",
            (row, p, b) => body([.. rows, row], row.Scope, p, b));
}

/// <summary>Reads list rows for generated hot-reload entries.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class HotSupport
{
    /// <summary>The item of a row, typed by a witness expression that is never run.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="witness">An expression of the list's sequence type; only its type is used.</param>
    /// <param name="row">The row object.</param>
    /// <returns>The row's current item.</returns>
    public static T Item<T>(Func<IEnumerable<T>> witness, object? row)
    {
        _ = witness;
        return ((Row<T>)row!).Item;
    }

    /// <summary>Makes the bridge for a keyed list; the compiler calls it so that the item type is inferred from the sequence expression.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">Evaluates the sequence, given the enclosing rows.</param>
    /// <returns>The bridge.</returns>
    public static EachBridge Bridge<T>(Func<object?[], IEnumerable<T>> items) => new EachBridge<T>(items);

    /// <summary>The position of a row.</summary>
    /// <param name="row">The row object.</param>
    /// <returns>Its current index.</returns>
    public static int Index(object? row) => ((IRowIndex)row!).Index;

    /// <summary>The state of a parameter or property as an object of a given type, used to check a boxed value.</summary>
    /// <typeparam name="T">The target type.</typeparam>
    /// <param name="value">The boxed value.</param>
    /// <param name="result">The value as <typeparamref name="T"/>.</param>
    /// <returns>Whether it fit.</returns>
    public static bool TryCast<T>(object? value, out T result)
    {
        if (value is T t)
        {
            result = t;
            return true;
        }

        result = default!;
        return value is null && default(T) is null;
    }
}

internal interface IRowIndex
{
    int Index { get; }
}
