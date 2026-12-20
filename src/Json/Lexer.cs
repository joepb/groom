using System;
using Groom.Core;
using static Groom.Json.TokenKind;

namespace Groom.Json;

internal sealed class Lexer
{
    private readonly DiagnosticCallback _onDiagnostic;
    private LookaheadReader _reader;

    public EndOfLine? DetectedEndOfLine => _reader.DetectedEndOfLine;

    public Lexer(string source, DiagnosticCallback onDiagnostic)
    {
        _onDiagnostic = onDiagnostic;
        _reader = new LookaheadReader(source);
    }

    public Token Next() => _reader.Peek() switch
    {
        null => Emit(EndOfFile, 0),
        '\r' when _reader.Peek(1) == '\n' => Emit(NewLine, 2),
        '\r' or '\n' => Emit(NewLine, 1),
        ' ' or '\t' => LexWhitespace(),
        '{' => Emit(BraceOpen, 1),
        '}' => Emit(BraceClose, 1),
        '[' => Emit(BracketOpen, 1),
        ']' => Emit(BracketClose, 1),
        ':' => Emit(Colon, 1),
        ',' => Emit(Comma, 1),
        '"' => LexString(),
        (>= '0' and <= '9') or '.' or '+' or '-' => LexNumber(),
        (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') => LexText(),
        _ => LexError(),
    };

    private Token LexWhitespace()
    {
        var len = 1;
        while (_reader.Peek(len) is ' ' or '\t')
            len++;
        return Emit(Whitespace, len);
    }

    private Token LexError()
    {
        var len = 1;
        while (_reader.Peek(len) is not (
            null or ' ' or '\t' or '\r' or '\n'
            or '{' or '}' or '[' or ']'
            or ':' or ',' or '"'
            or '.' or '+' or '-' or (>= '0' and <= '9')))
            len++;
        DiagnosticError("Unexpected token encountered", len);
        return Emit(Error, len);
    }


    private Token LexText()
    {
        var len = 1;
        while (_reader.Peek(len) is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9'))
            len++;
        switch (len)
        {
            case 4 when _reader.Matches("true"): return Emit(True, 4);
            case 5 when _reader.Matches("false"): return Emit(False, 5);
            case 4 when _reader.Matches("null"): return Emit(Null, 4);
        }
        DiagnosticError("Unexpected token encountered", len);
        return Emit(Error, len);
    }

    private Token LexNumber()
    {
        int len = 1;
        while (_reader.Peek(len) is (>= '0' and <= '9') or (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or '.' or '+' or '-')
            len++;

        var start = _reader.Peek() == '-' ? 1 : 0;
        var exp = false;
        var dec = false;

        for (var i = start; i <= len; i++)
        {
            switch (_reader.Peek(i))
            {
                case not (>= '0' and <= '9') when i == start:
                case '-' or '+':
                case '0' when i == start && _reader.Peek(start + 1) is not null and >= '0' and <= '9':
                case '.' when i == start || exp || dec || _reader.Peek(i + 1) is not (>= '0' and <= '9'):
                case 'e' or 'E' when i == start || exp:
                    DiagnosticWarning("Invalid formatted number", len);
                    return Emit(Number, len);
                case '.':
                    dec = true;
                    break;
                case 'e' or 'E':
                    if (_reader.Peek(i + 1) is '+' or '-')
                        i++;
                    if (_reader.Peek(i + 1) is not (>= '0' and <= '9'))
                    {
                        DiagnosticWarning("Invalid formatted number", len);
                        return Emit(Number, len);
                    }
                    exp = true;
                    break;
                case (>= 'a' and <= 'z') or (>= 'A' and <= 'Z'):
                    DiagnosticWarning("Invalid formatted number", len);
                    return Emit(Number, len);
            }
        }
        return Emit(Number, len);
    }

    private Token LexString()
    {
        var len = 1;
        while (true)
        {
            switch (_reader.Peek(len))
            {
                case null or '\r' or '\n':
                    DiagnosticError("Unterminated string", len);
                    return Emit(Error, len);
                case '"':
                    return Emit(QuotedString, len + 1);
                case < (char)0x20:
                    DiagnosticWarning("Disallowed character in string", len, 1);
                    break;
                case '\\':
                    len++;
                    switch (_reader.Peek(len))
                    {
                        case null or '\r' or '\n':
                            DiagnosticError("Unterminated string", len);
                            return Emit(Error, len);
                        case '"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't':
                            break;
                        case 'u':
                            var digits = 0;
                            while (digits < 4 && _reader.Peek(len + 1) is (>= '0' and <= '9') or (>= 'a' and <= 'f') or (>= 'A' and <= 'F'))
                            {
                                digits++;
                                len++;
                            }
                            if (digits < 4)
                            {
                                // Include the offending character, if there is one on this line.
                                var bad = _reader.Peek(len + 1) is null or '\r' or '\n' ? 0 : 1;
                                DiagnosticWarning("Invalid escape sequence in string", len - digits - 1, digits + 2 + bad);
                            }
                            break;
                        default:
                            DiagnosticWarning("Invalid escape sequence in string", len - 1, 2);
                            break;
                    }
                    break;
            }
            len++;
        }
    }

    private void DiagnosticWarning(string message, int len)
    {
        _onDiagnostic(
            DiagnosticSeverity.Warning,
            message,
            new Span(_reader.Position, len)
        );
    }

    private void DiagnosticWarning(string message, int offset, int len)
    {
        var position = _reader.PositionAtOffset(offset);
        _onDiagnostic(
            DiagnosticSeverity.Warning,
            message,
            new Span(position, len)
        );
    }

    private void DiagnosticError(string message, int len)
    {
        _onDiagnostic(
            DiagnosticSeverity.Error,
            message,
            new Span(_reader.Position, len)
        );
    }

    private void DiagnosticError(string message, int offset, int len)
    {
        var position = _reader.PositionAtOffset(offset);
        _onDiagnostic(
            DiagnosticSeverity.Error,
            message,
            new Span(position, len)
        );
    }

    private Token Emit(TokenKind kind, int len) => new(kind, _reader.Advance(len));
}
