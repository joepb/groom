namespace Groom.Core;

internal readonly record struct Span
{
    public readonly int Offset;
    public readonly int Line;
    public readonly int Column;
    public readonly int Length;

    public Span(int offset, int line, int column, int length)
    {
        Offset = offset;
        Line = line;
        Column = column;
        Length = length;
    }

    public Span(Position pos, int length)
    {
        Offset = pos.Offset;
        Line = pos.Line;
        Column = pos.Column;
        Length = length;
    }
}
