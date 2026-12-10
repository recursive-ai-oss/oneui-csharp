namespace OneUI.Components;

/// <summary>
/// An exception the DOM specifications name, raised where a script would see a <c>DOMException</c>: for example opening a modal dialog that
/// is already open non-modally, or showing a popover on an element that has none.
/// </summary>
public sealed class DomException : InvalidOperationException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="name">The DOMException name, such as <c>"InvalidStateError"</c> or <c>"NotSupportedError"</c>.</param>
    /// <param name="message">What was wrong and what to do instead.</param>
    public DomException(string name, string message)
        : base(message)
    {
        Name = name;
    }

    /// <summary>The DOMException name defined by the specification that raised it.</summary>
    public string Name { get; }
}
