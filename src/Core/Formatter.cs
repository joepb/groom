using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Groom.Core;

// One language: what it is called, which files it covers, and how to format it.
public abstract class Formatter
{
    // Only Groom's own assemblies add languages.
    private protected Formatter()
    {
    }

    public abstract string Name { get; }

    // With the leading dot, in lower case.
    public abstract IReadOnlyList<string> Extensions { get; }

    // Groom's opinion for this language, which .editorconfig and callers may override.
    public abstract FormatOptions DefaultOptions { get; }

    public abstract bool TryFormat(string source, FormatOptions options, DiagnosticCallback onDiagnostic, [NotNullWhen(true)] out string? formatted);
}

