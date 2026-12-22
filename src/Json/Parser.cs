using System;
using System.Collections.Generic;
using Groom.Core;

namespace Groom.Json;

internal sealed class Parser
{
    const int MaxNesting = 512;
    private readonly Lexer _lexer;
    private Token _current;

    public Parser(Lexer lexer)
    {
        _lexer = lexer;
        Advance();
    }

    public JsonNode Parse()
    {
        var root = ParseNode(1);
        if (_current.Kind != TokenKind.EndOfFile)
            throw new ParserException("Unexpected content after file", _current);
        return root;
    }

    private JsonNode ParseNode(int nesting)
    {
        var token = _current;
        Advance();
        return token.Kind switch
        {
            TokenKind.Literal => new JsonScalar(token.Span),
            TokenKind.BraceOpen => ParseObject(nesting),
            TokenKind.BracketOpen => ParseArray(nesting),
            TokenKind.EndOfFile => throw new ParserException("Unexpected end of file", token),
            _ => throw new ParserException("Unexpected token", token),
        };
    }

    private JsonObject ParseObject(int nesting)
    {
        if (nesting++ > MaxNesting)
            throw new ParserException("Nesting overflow", _current);

        if (_current.Kind == TokenKind.BraceClose)
        {
            Advance();
            return new JsonObject([]);
        }

        var members = new List<JsonMember>();
        while (true)
        {
            if (_current.Kind != TokenKind.Literal)
                throw new ParserException("Expected property name", _current);
            var name = _current;
            Advance();

            if (_current.Kind != TokenKind.Colon)
                throw new ParserException("Expected colon", _current);
            Advance();

            var node = ParseNode(nesting);

            members.Add(new JsonMember(name.Span, node));
            switch (_current.Kind)
            {
                case TokenKind.Comma:
                    Advance();
                    break;
                case TokenKind.BraceClose:
                    Advance();
                    return new JsonObject(members);
                default:
                    throw new ParserException("Expected comma or end of object", _current);
            }
        }
    }

    private JsonArray ParseArray(int nesting)
    {
        if (nesting++ > MaxNesting)
            throw new ParserException("Nesting overflow", _current);

        var items = new List<JsonNode>();
        if (_current.Kind == TokenKind.BracketClose)
        {
            Advance();
            return new JsonArray([]);
        }
        while (true)
        {
            var node = ParseNode(nesting);
            items.Add(node);
            switch (_current.Kind)
            {
                case TokenKind.Comma:
                    Advance();
                    break;
                case TokenKind.BracketClose:
                    Advance();
                    return new JsonArray(items);
                default:
                    throw new ParserException("Expected comma or end of array", _current);
            }
        }
    }

    private void Advance() => _current = _lexer.Next();

    private sealed class ParserException : FormattingException
    {
        public ParserException(string message, Token token) : base(message, token.Span)
        {
        }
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
    public Span Span { get; }
    public JsonScalar(Span span)
    {
        Span = span;
    }
}

readonly record struct JsonMember(Span Span, JsonNode Value);
