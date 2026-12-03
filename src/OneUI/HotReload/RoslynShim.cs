// The markup compiler's parser, language tables and diagnostic descriptors are compiled into this assembly too, so that a template
// edited in a running development build is checked exactly as the compiler checks it. Those files name two Roslyn types only to
// describe a diagnostic; these stand-ins carry the same id and message text without referencing Roslyn.
namespace Microsoft.CodeAnalysis;

internal enum DiagnosticSeverity
{
    Hidden,
    Info,
    Warning,
    Error,
}

internal sealed class DiagnosticDescriptor(string id, string title, string messageFormat, string category, DiagnosticSeverity severity, bool isEnabledByDefault, string helpLinkUri)
{
    public string Id { get; } = id;

    public string Title { get; } = title;

    public string MessageFormat { get; } = messageFormat;

    public string Category { get; } = category;

    public DiagnosticSeverity DefaultSeverity { get; } = severity;

    public bool IsEnabledByDefault { get; } = isEnabledByDefault;

    public string HelpLinkUri { get; } = helpLinkUri;
}
