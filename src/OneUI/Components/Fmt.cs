using System.Globalization;

namespace OneUI.Components;

/// <summary>Converts values to the text that template bindings write: invariant culture, lower-case <c>true</c>/<c>false</c>, empty for null. Used by generated code.</summary>
public static class Fmt
{
    /// <summary>Converts a value to text for a text node or a mixed attribute value.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>Its text; the empty string for null.</returns>
    public static string S<T>(T value) => N(value) ?? "";

    /// <summary>Converts a value to attribute text; null stays null so the attribute or style declaration is removed.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>Its text, or <see langword="null"/>.</returns>
    public static string? N<T>(T value) => value switch
    {
        null => null,
        string s => s,
        bool b => b ? "true" : "false",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };
}
