namespace Groom.Json;

internal enum TokenKind
{
    Error = 0,
    EndOfFile,
    Whitespace,
    NewLine,
    BraceOpen,
    BraceClose,
    BracketOpen,
    BracketClose,
    Colon,
    Comma,
    QuotedString,
    Number,
    True,
    False,
    Null,
}
