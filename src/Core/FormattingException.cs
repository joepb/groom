using System;

namespace Groom.Core;

public class FormattingException : Exception
{
    internal FormattingException(string message, Position position, int length)
        : base(message)
    {
        Offset = position.Offset;
        Line = position.Line;
        Column = position.Column;
        Length = length;
    }

    public int Offset { get; }
    public int Line { get; }
    public int Column { get; }
    public int Length { get; }
}
