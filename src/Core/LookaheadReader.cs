using System;

namespace Groom.Core;

internal sealed class LookaheadReader
{
    private readonly string _source;

    private int _offset;
    private int _line;
    private int _column;
    public EndOfLine? DetectedEndOfLine { get; private set; }
    public Position Position => new(_offset, _line, _column);

    public LookaheadReader(string source)

    {
        _source = source;
    }

    public void Advance(int length = 1)
    {
        for (int i = 0; i < length; i++)
        {
            var c = _source[_offset];
            _offset++;
            _column++;

            DetectedEndOfLine ??= c switch
            {
                '\r' when Peek() is '\n' => EndOfLine.CrLf,
                '\r' => EndOfLine.Cr,
                '\n' => EndOfLine.Lf,
                _ => null
            };

            if (c is '\r' && Peek() is not '\n' || c is '\n')
            {
                _line++;
                _column = 0;
            }
        }
    }

    public bool Matches(string match)
    {
        for (int i = 0; i < match.Length; i++)
            if (Peek(i) != match[i])
                return false;
        return true;
    }

    public char? Peek(int offset = 0)
    {
        if (_offset + offset >= _source.Length)
            return null;
        return _source[_offset + offset];
    }

    internal Position PositionAtOffset(int offset)
    {
        var pos = Position;
        for (int i = 0; i < offset; i++)
        {
            var c = _source[pos.Offset];
            pos = new Position(pos.Offset + 1, pos.Line, pos.Column + 1);
            if (c is '\r' && Peek() is not '\n' || c is '\n')
                pos = new Position(pos.Offset, pos.Line + 1, 0);
        }
        return pos;
    }

    internal string GetString(int len) => _source.Substring(_offset, len);
}
