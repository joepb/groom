namespace Groom.Core;

public sealed record FormatOptions
{
    internal static readonly FormatOptions Default = new()
    {
        LineWidth = 120,
        IndentSize = 4,
        UseTabs = false,
        EndOfLine = "\n",
        FinalNewLine = true,
        TrimTrailingWhitespace = true
    };

    public required int LineWidth { get; init; }
    public required int IndentSize { get; init; }
    public required bool UseTabs { get; init; }
    public required string EndOfLine { get; init; }
    public required bool FinalNewLine { get; init; }
    public required bool TrimTrailingWhitespace { get; init; }
}
