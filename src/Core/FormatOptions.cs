namespace Groom.Core;

public sealed record FormatOptions
{
    // What the languages start from. Each states its own differences.
    internal static readonly FormatOptions Default = new()
    {
        MaxLineLength = 120,
        IndentSize = 4,
        IndentStyle = IndentStyle.Space,
        EndOfLine = EndOfLine.Auto,
        InsertFinalNewline = true,
        TrimTrailingWhitespace = true
    };

    // The width that layout aims for. Text that cannot be broken may go past it.
    public required int MaxLineLength { get; init; }
    public required int IndentSize { get; init; }
    public required IndentStyle IndentStyle { get; init; }
    public required EndOfLine EndOfLine { get; init; }
    public required bool InsertFinalNewline { get; init; }
    public required bool TrimTrailingWhitespace { get; init; }

    // Settles Auto with the first line ending the language's parser came across, if any.
    internal FormatOptions Resolve(EndOfLine? firstInSource) =>
        EndOfLine == EndOfLine.Auto ? this with { EndOfLine = firstInSource ?? EndOfLine.Lf } : this;
}
