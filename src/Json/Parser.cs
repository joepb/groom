using System;
using System.Collections.Generic;
using Groom.Core;

namespace Groom.Json;

internal sealed class Parser
{
    const int MaxNesting = 512;
    private readonly Lexer _lexer;
    private Token _current;
    private EndOfLine? _firstEndOfLine;

    private Parser(string source)
    {
        _lexer = new Lexer(source);
        Advance();
    }

    public static ParsedJson Parse(string source)
    {
        var parser = new Parser(source);
        var root = parser.ParseNode(1);
        parser.Expect(TokenKind.EndOfFile);
        return new ParsedJson(root, parser._firstEndOfLine);
    }

    private JsonNode ParseNode(int nesting)
    {
        var token = _current;
        Advance();
        return token.Kind switch
        {
            TokenKind.String
            or TokenKind.Number
            or TokenKind.Null
            or TokenKind.Boolean => new JsonScalar(token),
            TokenKind.BraceOpen => ParseObject(nesting),
            TokenKind.BracketOpen => ParseArray(nesting),
            TokenKind.EndOfFile => throw new UnexpectedEndOfFileException(token),
            _ => throw new UnexpectedTokenException(token),
        };
    }

    private JsonObject ParseObject(int nesting)
    {
        if (nesting++ > MaxNesting)
            throw new NestingOverflowException(_current);

        if (_current.Kind == TokenKind.BraceClose)
        {
            Advance();
            return new JsonObject([]);
        }
        var members = new List<JsonMember>();
        while (true)
        {
            var name = Expect(TokenKind.String);
            Expect(TokenKind.Colon);
            members.Add(new JsonMember(name, ParseNode(nesting)));
            if (_current.Kind == TokenKind.BraceClose)
            {
                Advance();
                return new JsonObject(members);
            }
            Expect(TokenKind.Comma);
        }
    }

    private JsonArray ParseArray(int nesting)
    {
        if (nesting++ > MaxNesting)
            throw new NestingOverflowException(_current);


        var items = new List<JsonNode>();
        if (_current.Kind == TokenKind.BracketClose)
        {
            Advance();
            return new JsonArray([]);
        }
        while (true)
        {
            items.Add(ParseNode(nesting));
            if (_current.Kind == TokenKind.BracketClose)
            {
                Advance(); return new JsonArray(items);
            }
            Expect(TokenKind.Comma);
        }
    }

    private void Advance()
    {
        do
        {
            _current = _lexer.Next();
            if (_current.Kind == TokenKind.NewLine)
                _firstEndOfLine ??= ToEndOfLine(_current);
        }
        while (_current.Kind is TokenKind.Whitespace or TokenKind.NewLine);
    }

    private EndOfLine ToEndOfLine(Token newLine) => _lexer.GetValue(newLine) switch
    {
        "\r\n" => EndOfLine.CrLf,
        "\r" => EndOfLine.Cr,
        _ => EndOfLine.Lf,
    };

    private Token Expect(TokenKind kind)
    {
        if (_current.Kind != kind)
        {
            if (_current.Kind == TokenKind.EndOfFile)
                throw new UnexpectedEndOfFileException(_current);
            else
                throw new UnexpectedTokenException(_current, kind);
        }
        var token = _current;
        Advance();
        return token;
    }
}

// What the parser found: the tree, and the one fact about the layout that formatting keeps.
internal readonly record struct ParsedJson(JsonNode Root, EndOfLine? FirstEndOfLine);

internal closed class JsonNode;

sealed class JsonObject : JsonNode
{
    public IReadOnlyList<JsonMember> Members { get; }
    public JsonObject(IEnumerable<JsonMember> members)
    {
        Members = [.. members];
    }

}
sealed class JsonArray : JsonNode
{
    public IReadOnlyList<JsonNode> Items { get; }
    public JsonArray(IEnumerable<JsonNode> items)
    {
        Items = [.. items];
    }
}

sealed class JsonScalar : JsonNode
{
    public Token Token { get; }
    public JsonScalar(Token token)
    {
        Token = token;
    }
}

readonly record struct JsonMember(Token Name, JsonNode Value);
