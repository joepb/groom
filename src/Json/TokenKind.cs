namespace Groom.Json;

internal enum TokenKind
{
    EndOfFile = 0,
    BraceOpen,
    BraceClose,
    BracketOpen,
    BracketClose,
    Colon,
    Comma,
    Literal
}
