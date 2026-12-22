using System;
using Groom.Core;
using static Groom.Json.TokenKind;

namespace Groom.Json;

internal sealed class Lexer
{
    private readonly LookaheadReader _reader;

    public Lexer(LookaheadReader reader)
    {
        _reader = reader;
    }

    public Token Next()
    {
        while (_reader.Peek() is '\r' or '\n' or '\t' or ' ')
            _reader.Advance();

        return _reader.Peek() switch
        {
            null => Emit(EndOfFile, 0),
            '{' => Emit(BraceOpen, 1),
            '}' => Emit(BraceClose, 1),
            '[' => Emit(BracketOpen, 1),
            ']' => Emit(BracketClose, 1),
            ':' => Emit(Colon, 1),
            ',' => Emit(Comma, 1),
            '"' => LexString(),
            _ => LexLiteral(),
        };
    }


    private Token LexLiteral()
    {
        int len = 1;
        while (_reader.Peek(len) is not (null or '"' or '{' or '}' or '[' or ']' or ',' or ':' or ' ' or '\t' or '\r' or '\n'))
            len++;
        return Emit(Literal, len);
    }

    private Token LexString()
    {
        var len = 1;
        while (true)
        {
            switch (_reader.Peek(len))
            {
                case '"':
                    return Emit(Literal, ++len);
                case null or '\r' or '\n':
                    throw new LexerException("Unterminated string", this, len);
                case '\\' when _reader.Peek(++len) is null or '\r' or '\n':
                    throw new LexerException("Unterminated string", this, len);
            }
            len++;
        }
    }

    private Token Emit(TokenKind kind, int len) => new(kind, _reader.Advance(len));

    private sealed class LexerException : FormattingException
    {
        public LexerException(string message, Lexer lexer, int length) : base(message, new Span(lexer._reader.Position, length))
        {
        }
    }
}
