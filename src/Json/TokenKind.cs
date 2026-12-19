namespace Groom.Json;

internal enum TokenKind
{
    EndOfFile = 0,
    Whitespace,
    NewLine,
    BraceOpen,
    BraceClose,
    BracketOpen,
    BracketClose,
    Colon,
    Comma,
    String,
    Number,
    Boolean,
    Null,
}
