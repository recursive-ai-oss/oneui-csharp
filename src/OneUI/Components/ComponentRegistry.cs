using OneUI.Generators.Template;

namespace OneUI.Components;

/// <summary>
/// The top-level components an app offers to a host under custom element tag names: tag name to a factory that makes a fresh component.
/// A host with its own custom element registry (a script runtime's <c>customElements.define</c>, or a browser page) defines one element per
/// entry and, when an element connects, calls <see cref="Create(string)"/> and mounts the result in a <see cref="UiContext"/> of its own.
/// </summary>
/// <remarks>Members may be called from any thread; each call is atomic. A factory runs on the thread of the caller of <see cref="Create(string)"/>.</remarks>
public sealed class ComponentRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Func<Component>> _factories = new(StringComparer.Ordinal);

    /// <summary>Creates an empty registry.</summary>
    public ComponentRegistry()
    {
    }

    /// <summary>A registry for the process, for apps that have no reason to carry their own.</summary>
    public static ComponentRegistry Default { get; } = new();

    /// <summary>The tags defined so far, sorted ordinally.</summary>
    public IReadOnlyList<string> Tags
    {
        get
        {
            lock (_gate)
            {
                string[] tags = [.. _factories.Keys];
                Array.Sort(tags, StringComparer.Ordinal);
                return tags;
            }
        }
    }

    /// <summary>Defines a component under a custom element tag.</summary>
    /// <param name="tagName">The tag: a valid custom element name (HTML Standard 4.13.2): lower case, with a hyphen, not one of the reserved names.</param>
    /// <param name="factory">Makes a new component for each element; called once per element that connects.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The tag is not a valid custom element name, or is already defined.</exception>
    public void Define(string tagName, Func<Component> factory)
    {
        ArgumentNullException.ThrowIfNull(tagName);
        ArgumentNullException.ThrowIfNull(factory);
        if (!HtmlSupport.IsValidCustomElementName(tagName, out string? problem))
        {
            throw new ArgumentException($"'{tagName}' is not a valid custom element name: {problem}.", nameof(tagName));
        }

        lock (_gate)
        {
            if (!_factories.TryAdd(tagName, factory))
            {
                throw new ArgumentException($"'{tagName}' is already defined.", nameof(tagName));
            }
        }
    }

    /// <summary>Whether a tag is defined.</summary>
    /// <param name="tagName">The tag.</param>
    /// <returns>True when it is.</returns>
    public bool IsDefined(string tagName)
    {
        ArgumentNullException.ThrowIfNull(tagName);
        lock (_gate)
        {
            return _factories.ContainsKey(tagName);
        }
    }

    /// <summary>Makes a new component for a tag.</summary>
    /// <param name="tagName">The tag.</param>
    /// <returns>A component not yet mounted anywhere.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tagName"/> is <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">The tag is not defined.</exception>
    /// <exception cref="InvalidOperationException">The factory returned <see langword="null"/>.</exception>
    public Component Create(string tagName)
    {
        ArgumentNullException.ThrowIfNull(tagName);
        Func<Component> factory;
        lock (_gate)
        {
            if (!_factories.TryGetValue(tagName, out factory!))
            {
                throw new KeyNotFoundException($"No component is defined for '{tagName}'.");
            }
        }

        return factory() ?? throw new InvalidOperationException($"The factory for '{tagName}' returned null.");
    }
}
