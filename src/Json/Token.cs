namespace Groom.Json;

internal readonly struct Token
{
    public Token(TokenKind kind, int start, int length)
    {
        Kind = kind;
        Start = start;
        Length = length;
    }
    public readonly TokenKind Kind;
    public readonly int Start;
    public readonly int Length;
}
