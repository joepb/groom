using System;
using System.Collections.Generic;

namespace Groom.Json;

internal sealed class Parser
{
    const int MaxNesting = 512;
    private readonly Lexer _lexer;
    private Token _current;

    private Parser(string source)
    {
        _lexer = new Lexer(source);
        Advance();
    }

    public static JsonNode Parse(string source)
    {
        var parser = new Parser(source);
        var root = parser.ParseNode(1);
        parser.Expect(TokenKind.EndOfFile);
        return root;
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
            TokenKind.EndOfFile => throw new Exception("Unexpected end of file"),// TODO Diagnostics
            _ => throw new Exception($"Unexpected {token.Kind} token"),// TODO Diagnostics
        };
    }

    private JsonObject ParseObject(int nesting)
    {
        if (nesting++ > MaxNesting)
            throw new Exception($"Object nesting exceeded the maximum of {MaxNesting} levels deep");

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
            throw new Exception($"Object nesting exceeded the maximum of {MaxNesting} levels deep");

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
        }
        while (_current.Kind is TokenKind.Whitespace or TokenKind.NewLine);
    }

    private Token Expect(TokenKind kind)
    {
        if (_current.Kind != kind)
            throw new Exception($"expected {kind}"); // TODO Diagnostics
        var token = _current;
        Advance();
        return token;
    }
}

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
