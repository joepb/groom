namespace Groom.Json;

internal readonly struct Token
{
    public Token(TokenKind kind, int offset, int length)
    {
        Kind = kind;
        Offset = offset;
        Length = length;
    }
    public readonly TokenKind Kind;
    public readonly int Offset;
    public readonly int Length;
}
