using System;
using System.Collections.Generic;
using Groom.Core;

namespace Groom.Json;

internal sealed class Parser
{
    const int MaxNesting = 512;
    private readonly DiagnosticCallback _onDiagnostic;
    private readonly Lexer _lexer;
    private Token _current;
    public EndOfLine? DetectedEndOfLine => _lexer.DetectedEndOfLine;

    private Parser(string source, DiagnosticCallback onDiagnostic)
    {
        _onDiagnostic = onDiagnostic;
        _lexer = new Lexer(source, onDiagnostic);
        Advance();
    }

    public static JsonNode? Parse(string source, DiagnosticCallback onDiagnostic, out EndOfLine? detectedEndOfLine)
    {
        var parser = new Parser(source, onDiagnostic);
        var root = parser.ParseNode(1);

        detectedEndOfLine = parser.DetectedEndOfLine;

        if (root is null)
            return null;

        if (parser._current.Kind != TokenKind.EndOfFile)
        {
            parser.DiagnosticError("Unexpected content after file");
            return null;
        }

        return root;
    }

    private JsonNode? ParseNode(int nesting)
    {
        var token = _current;
        Advance();
        switch (token.Kind)
        {
            case TokenKind.QuotedString
                or TokenKind.Number
                or TokenKind.Null
                or TokenKind.True
                or TokenKind.False:
                return new JsonScalar(token.Span);
            case TokenKind.BraceOpen: return ParseObject(nesting);
            case TokenKind.BracketOpen: return ParseArray(nesting);
            case TokenKind.EndOfFile:
                DiagnosticError("Unexpected end of file", token);
                return null;
            default:
                DiagnosticError("Unexpected token", token);
                return null;
        }
    }

    private JsonObject? ParseObject(int nesting)
    {
        if (nesting++ > MaxNesting)
        {
            DiagnosticError("Nesting overflow");
            return null;
        }

        if (_current.Kind == TokenKind.BraceClose)
        {
            Advance();
            return new JsonObject([]);
        }
        var members = new List<JsonMember>();
        while (true)
        {
            if (_current.Kind != TokenKind.QuotedString)
            {
                DiagnosticError("Expected property name");
                return null;
            }
            var name = _current;
            Advance();

            if (_current.Kind != TokenKind.Colon)
            {
                DiagnosticError("Expected colon");
                return null;
            }
            Advance();

            var node = ParseNode(nesting);
            if (node is null)
                return null;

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
                    DiagnosticError("Expected comma or end of object");
                    return null;
            }
        }
    }

    private JsonArray? ParseArray(int nesting)
    {
        if (nesting++ > MaxNesting)
        {
            DiagnosticError("Nesting overflow");
            return null;
        }

        var items = new List<JsonNode>();
        if (_current.Kind == TokenKind.BracketClose)
        {
            Advance();
            return new JsonArray([]);
        }
        while (true)
        {
            var node = ParseNode(nesting);
            if (node is null)
                return null;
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
                    DiagnosticError("Expected comma or end of array");
                    return null;
            }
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

    private void DiagnosticError(string message, Token? token = null)
    {
        token ??= _current;
        // Suppress error tokens as the lexer will have reported them already
        if (token.Value.Kind != TokenKind.Error)
            _onDiagnostic(DiagnosticSeverity.Error, message, token.Value.Span);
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
