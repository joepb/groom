namespace Groom.Json;

internal enum TokenKind
{
    Error = 0,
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
    EndOfFile
}
