using System.Collections.Generic;

namespace Groom.Core;

internal interface IFormatter
{
    string Name { get; }

    // With the leading dot, in lower case.
    IReadOnlyList<string> Extensions { get; }

    // Groom's opinion for this language, which .editorconfig and callers may override.
    FormatOptions DefaultOptions { get; }

    string Format(string source, FormatOptions options);
}
