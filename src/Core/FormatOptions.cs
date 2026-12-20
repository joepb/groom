namespace Groom.Core;

public sealed record FormatOptions
{
    internal static readonly FormatOptions Default = new()
    {
        LineWidth = 120,
        IndentSize = 4,
        UseTabs = false,
        EndOfLine = EndOfLine.Auto,
        FinalNewLine = true,
        TrimTrailingWhitespace = true
    };

    public required int LineWidth { get; init; }
    public required int IndentSize { get; init; }
    public required bool UseTabs { get; init; }
    public required EndOfLine EndOfLine { get; init; }
    public required bool FinalNewLine { get; init; }
    public required bool TrimTrailingWhitespace { get; init; }

    // Settles Auto with the first line ending the language's parser came across, if any.
    internal FormatOptions Resolve(EndOfLine? firstInSource) =>
        EndOfLine == EndOfLine.Auto ? this with { EndOfLine = firstInSource ?? EndOfLine.Lf } : this;
}
