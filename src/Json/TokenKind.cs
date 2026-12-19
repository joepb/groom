namespace Groom.Json;

internal enum TokenKind
{
    Error = -1,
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
