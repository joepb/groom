namespace Groom.Core;

internal interface IFormatter
{
    // Groom's opinion for this language, which .editorconfig and callers may override.
    FormatOptions DefaultOptions { get; }

    string Format(string source, FormatOptions options);
}
