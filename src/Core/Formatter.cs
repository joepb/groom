using System.Collections.Generic;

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

    public string Format(string source) => Format(source, DefaultOptions);

    public abstract string Format(string source, FormatOptions options);
}
