using System;

namespace Groom.Json;

internal sealed class Lexer
{
    private readonly string _src;
    private int _pos;
    public Lexer(string source)
    {
        _src = source ?? throw new ArgumentNullException(nameof(source));
    }

    public string GetValue(Token token)
    {
        return _src.Substring(token.Offset, token.Length);
    }

    public Token Next()
    {
        if (_pos >= _src.Length)
            return new Token(TokenKind.EndOfFile, _pos, 0);

        switch (Peek())
        {
            case '\r' when Peek(1) == '\n': return Emit(TokenKind.NewLine, 2);
            case '\r' or '\n': return Emit(TokenKind.NewLine, 1);
            case ' ' or '\t':
                {
                    var len = 1;
                    while (Peek(len) is ' ' or '\t')
                        len++;
                    return Emit(TokenKind.Whitespace, len);
                }
            case '{': return Emit(TokenKind.BraceOpen, 1);
            case '}': return Emit(TokenKind.BraceClose, 1);
            case '[': return Emit(TokenKind.BracketOpen, 1);
            case ']': return Emit(TokenKind.BracketClose, 1);
            case ':': return Emit(TokenKind.Colon, 1);
            case ',': return Emit(TokenKind.Comma, 1);
            case '"': return LexString();
            case (>= '0' and <= '9') or '.' or '+' or '-': return LexNumber();
            case (>= 'a' and <= 'z') or (>= 'A' and <= 'Z'):
                {
                    var len = 1;
                    while (Peek(len) is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9'))
                        len++;
                    return len switch
                    {
                        4 when Matches("true") => Emit(TokenKind.Boolean, 4),
                        5 when Matches("false") => Emit(TokenKind.Boolean, 5),
                        4 when Matches("null") => Emit(TokenKind.Null, 4),
                        _ => throw new InvalidTokenException(_pos, len),
                    };
                }
            default:
                {
                    var len = 1;
                    while (Peek(len) is not (
                        null or ' ' or '\t' or '\r' or '\n'
                        or '{' or '}' or '[' or ']'
                        or ':' or ',' or '"'
                        or '.' or '+' or '-' or (>= '0' and <= '9')))
                        len++;
                    throw new InvalidTokenException(_pos, len);
                }
        }
    }

    private Token LexNumber()
    {
        int len = 1;
        while (Peek(len) is (>= '0' and <= '9') or (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or '.' or '+' or '-')
            len++;

        var start = Peek() == '-' ? 1 : 0;
        var exp = false;
        var dec = false;

        for (var i = start; i <= len; i++)
        {
            switch (Peek(i))
            {
                case not (>= '0' and <= '9') when i == start:
                case '-' or '+':
                case '0' when i == start && Peek(start + 1) is not null and >= '0' and <= '9':
                case '.' when i == start || exp || dec || Peek(i + 1) is not (>= '0' and <= '9'):
                case 'e' or 'E' when i == start || exp:
                    throw new InvalidNumberException(_pos, len);
                case '.':
                    dec = true;
                    break;
                case 'e' or 'E':
                    if (Peek(i + 1) is '+' or '-')
                        i++;
                    if (Peek(i + 1) is not (>= '0' and <= '9'))
                        throw new InvalidNumberException(_pos, len);
                    exp = true;
                    break;
                case (>= 'a' and <= 'z') or (>= 'A' and <= 'Z'):
                    throw new InvalidNumberException(_pos, len);
            }
        }
        return Emit(TokenKind.Number, len);
    }

    private Token LexString()
    {
        var len = 1;
        while (true)
        {
            if (_pos + len >= _src.Length)
                throw new UnterminatedStringException(_pos, len);
            switch (Peek(len))
            {
                case '"':
                    return Emit(TokenKind.String, len + 1);
                case '\r' or '\n':
                    throw new UnterminatedStringException(_pos, len);
                case < (char)0x20:
                    throw new InvalidStringCharacterException(_pos, len);
                case '\\':
                    len++;
                    switch (Peek(len))
                    {
                        case null or '\r' or '\n':
                            throw new UnterminatedStringException(_pos, len);
                        case '"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't':
                            break;
                        case 'u':
                            for (int i = 0; i < 4; i++)
                            {
                                if (Peek(len + 1) is not (>= '0' and <= '9') and not (>= 'a' and <= 'f') and not (>= 'A' and <= 'F'))
                                    throw new InvalidEscapeSequenceException(_pos, len);
                                len++;
                            }
                            break;
                        default:
                            throw new InvalidEscapeSequenceException(_pos, len);
                    }
                    break;
            }
            len++;
        }
    }

    private char? Peek(int offset = 0)
    {
        var i = _pos + offset;
        return i < _src.Length ? _src[i] : null;
    }

    private bool Matches(string match)
    {
        for (int i = 0; i < match.Length; i++)
            if (Peek(i) != match[i])
                return false;
        return true;
    }

    private Token Emit(TokenKind kind, int len)
    {
        var start = _pos;
        _pos += len;
        return new Token(kind, start, len);
    }
}
