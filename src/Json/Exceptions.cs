using Groom.Core;

namespace Groom.Json;

internal sealed class UnexpectedEndOfFileException : PositionedException
{
    internal UnexpectedEndOfFileException(Token token) : base("Unexpected end of file", token.Offset, token.Length)
    {
    }
}

internal sealed class UnexpectedTokenException : PositionedException
{
    internal UnexpectedTokenException(Token token) : base($"Unexpected token '{token.Kind}' encountered", token.Offset, token.Length)
    {
    }

    internal UnexpectedTokenException(Token token, TokenKind expected) : base($"Unexpected token '{token.Kind}' encountered, expected '{expected}'", token.Offset, token.Length)
    {
    }
}

internal sealed class NestingOverflowException : PositionedException
{
    internal NestingOverflowException(Token token) : base("Object nested too deep", token.Offset, token.Length)
    {
    }
}

internal class InvalidTokenException : PositionedException
{

    internal InvalidTokenException(int offset, int length) : this("Invalid token", offset, length)
    {
    }

    internal InvalidTokenException(string message, int offset, int length) : base(message, offset, length)
    {
    }
}

internal sealed class UnterminatedStringException : InvalidTokenException
{
    internal UnterminatedStringException(int offset, int length) : base("Unterminated string", offset, length)
    {
    }
}

internal sealed class InvalidStringCharacterException : InvalidTokenException
{
    internal InvalidStringCharacterException(int offset, int length) : base("Invalid character in string", offset, length)
    {
    }
}
internal sealed class InvalidEscapeSequenceException : InvalidTokenException
{
    internal InvalidEscapeSequenceException(int offset, int length) : base("Invalid escape sequence", offset, length)
    {
    }
}

internal sealed class InvalidNumberException : InvalidTokenException
{
    internal InvalidNumberException(int offset, int length) : base("Invalid number", offset, length)
    {
    }
}

internal sealed class UnexpectedCharacterException : InvalidTokenException
{
    internal UnexpectedCharacterException(int offset, int length) : base("Unexpected token", offset, length)
    {
    }
}

