using System;

namespace Groom.Core;

public class FormattingException : Exception
{
    internal FormattingException(string message, Span span)
        : base(message)
    {
        Offset = span.Offset;
        Line = span.Line;
        Column = span.Column;
        Length = span.Length;
    }

    public int Offset { get; }
    public int Line { get; }
    public int Column { get; }
    public int Length { get; }
}
