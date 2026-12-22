using System;
using System.Collections.Generic;
using Groom.Core;
using Groom.Json;
using Xunit;

namespace Groom.Tests.Json;

public class JsonLexerTests
{
    // Lexes the whole source. Every test goes through here, so each one also checks that the tokens
    // come in order without overlapping, that only whitespace is left out between them, and that
    // the line and column of every token agree with its offset.
    private static List<(TokenKind Kind, string Text)> Lex(string source)
    {
        var lexer = new Lexer(new LookaheadReader(source));
        var tokens = new List<(TokenKind, string)>();
        var previousEnd = 0;

        while (true)
        {
            Assert.True(tokens.Count <= source.Length + 1, "lexer does not make progress");

            var token = lexer.Next();
            var span = token.Position;
            Assert.InRange(span.Offset, previousEnd, source.Length);
            Assert.InRange(span.Offset + token.Content.Length, 0, source.Length);
            Assert.Equal(source.Substring(span.Offset, token.Content.Length), token.Content);
            Assert.All(source[previousEnd..span.Offset], c => Assert.True(" \t\r\n".Contains(c), $"skipped {c}"));
            Assert.Equal(LineAndColumn(source, span.Offset), (span.Line, span.Column));

            if (token.Kind == TokenKind.EndOfFile)
            {
                Assert.Equal(source.Length, span.Offset);
                Assert.Equal(0, token.Content.Length);
                tokens.Add((token.Kind, ""));
                return tokens;
            }

            Assert.True(token.Content.Length > 0, "a token that is not EndOfFile must not be empty");
            tokens.Add((token.Kind, token.Content));
            previousEnd = span.Offset + token.Content.Length;
        }
    }

    // Zero-based, worked out independently of the reader under test.
    private static (int Line, int Column) LineAndColumn(string source, int offset)
    {
        var line = 0;
        var lineStart = 0;
        for (var i = 0; i < offset; i++)
        {
            if (source[i] == '\n' || (source[i] == '\r' && (i + 1 >= source.Length || source[i + 1] != '\n')))
            {
                line++;
                lineStart = i + 1;
            }
        }

        return (line, offset - lineStart);
    }

    private static void AssertTokens(string source, params (TokenKind Kind, string Text)[] expected)
    {
        var all = new List<(TokenKind, string)>(expected) { (TokenKind.EndOfFile, "") };
        Assert.Equal(all, Lex(source));
    }

    private static void AssertLiteral(string source) => AssertTokens(source, (TokenKind.Literal, source));

    // Where a string starts: that is where an unterminated one is reported.
    private static void AssertUnterminated(string source, int offset, int line, int column)
    {
        var error = Assert.ThrowsAny<FormattingException>(() => Lex(source));
        Assert.Equal((offset, line, column), (error.Offset, error.Line, error.Column));
    }

    // TokenKind is internal and xUnit test classes must be public, so theories pass kinds by name.

    // ---- structure ----

    [Fact]
    public void Empty_IsOnlyEndOfFile()
    {
        AssertTokens("");
    }

    [Theory]
    [InlineData("{", "BraceOpen")]
    [InlineData("}", "BraceClose")]
    [InlineData("[", "BracketOpen")]
    [InlineData("]", "BracketClose")]
    [InlineData(":", "Colon")]
    [InlineData(",", "Comma")]
    public void Punctuation(string source, string kind)
    {
        AssertTokens(source, (Enum.Parse<TokenKind>(kind), source));
    }

    [Fact]
    public void EndOfFile_IsRepeatable()
    {
        var lexer = new Lexer(new LookaheadReader(""));
        Assert.Equal(TokenKind.EndOfFile, lexer.Next().Kind);
        Assert.Equal(TokenKind.EndOfFile, lexer.Next().Kind);
    }

    // ---- whitespace ----

    [Theory]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData(" \t \t")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    [InlineData(" \t\n  \r\n\r\r\n")]
    public void Whitespace_IsNotATokenAndEndsAtTheEnd(string source)
    {
        AssertTokens(source);
    }

    [Fact]
    public void Whitespace_BetweenTokensIsSkipped()
    {
        AssertTokens(
            " [ \t1\r\n,\n2\r]  ",
            (TokenKind.BracketOpen, "["),
            (TokenKind.Literal, "1"),
            (TokenKind.Comma, ","),
            (TokenKind.Literal, "2"),
            (TokenKind.BracketClose, "]"));
    }

    // ---- literals: everything that is not punctuation, whitespace or a string ----

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("null")]
    [InlineData("0")]
    [InlineData("-0")]
    [InlineData("12")]
    [InlineData("-1.50")]
    [InlineData("1E+5")]
    [InlineData("123456789012345678901234567890")]
    public void Literals_Valid(string source)
    {
        AssertLiteral(source);
    }

    // Groom does not validate content: whatever is not structure is kept as written.
    [Theory]
    [InlineData("tru")]
    [InlineData("True")]
    [InlineData("NULL")]
    [InlineData("01")]
    [InlineData("+1")]
    [InlineData(".5")]
    [InlineData("1.")]
    [InlineData("1.5.2")]
    [InlineData("0x1F")]
    [InlineData("NaN")]
    [InlineData("-Infinity")]
    [InlineData("12abc")]
    [InlineData("@")]
    [InlineData("'a'")]
    [InlineData("//")]
    [InlineData("é€😀")]
    [InlineData("a\0b")]
    public void Literals_Anything_IsOneToken(string source)
    {
        AssertLiteral(source);
    }

    [Theory]
    [InlineData(",", "Comma")]
    [InlineData("]", "BracketClose")]
    [InlineData("}", "BraceClose")]
    [InlineData(":", "Colon")]
    public void Literal_EndsAtPunctuation(string next, string kind)
    {
        // The trailing 1 makes sure the lexer looks at the character right after the literal,
        // not one position further.
        AssertTokens(
            "abc" + next + "1",
            (TokenKind.Literal, "abc"),
            (Enum.Parse<TokenKind>(kind), next),
            (TokenKind.Literal, "1"));
    }

    // A quote starts a string, even right behind a literal. The parser rejects the two values in a row.
    [Fact]
    public void Literal_EndsAtAQuote()
    {
        AssertTokens("abc\"def\"", (TokenKind.Literal, "abc"), (TokenKind.Literal, "\"def\""));
    }

    [Fact]
    public void Literal_FollowedByAnUnterminatedString_IsAnErrorAtTheQuote()
    {
        AssertUnterminated("abc\"def", 3, 0, 3);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void Literal_EndsAtWhitespace(string next)
    {
        AssertTokens("abc" + next + "1", (TokenKind.Literal, "abc"), (TokenKind.Literal, "1"));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData("a\0b")]
    public void Literal_AtTheEndOfTheSource_IsComplete(string source)
    {
        AssertLiteral(source);
    }

    // ---- strings: one literal, from quote to quote ----

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"abc\"")]
    [InlineData("\"a b\"")]
    [InlineData("\"é€😀\"")]
    [InlineData("\"{[,:]}\"")]
    [InlineData("\"a\\\"b\"")]
    [InlineData("\"a\\\\\"")]
    [InlineData("\"\\/\\b\\f\\n\\r\\t\"")]
    [InlineData("\"\\u00e9\"")]
    [InlineData("\"\\uD83D\\uDE00\"")]
    public void Strings_Valid(string source)
    {
        AssertLiteral(source);
    }

    // Content is not checked: bad escapes and raw control characters are kept as written.
    [Theory]
    [InlineData("\"a\tb\"")]
    [InlineData("\"a\u0001b\"")]
    [InlineData("\"a\0b\"")]
    [InlineData("\"\\q\"")]
    [InlineData("\"\\x41\"")]
    [InlineData("\"\\u\"")]
    [InlineData("\"\\u12G4\"")]
    [InlineData("\"\\ \"")]
    [InlineData("\"a\\qb\\nc\"")]
    public void Strings_BadContent_IsKept(string source)
    {
        AssertLiteral(source);
    }

    [Fact]
    public void String_EndsAtClosingQuote()
    {
        AssertTokens(
            "\"a\":\"b\"",
            (TokenKind.Literal, "\"a\""),
            (TokenKind.Colon, ":"),
            (TokenKind.Literal, "\"b\""));
    }

    [Fact]
    public void String_EscapedBackslashBeforeClosingQuote_EndsTheString()
    {
        AssertTokens(
            "\"a\\\\\":1",
            (TokenKind.Literal, "\"a\\\\\""),
            (TokenKind.Colon, ":"),
            (TokenKind.Literal, "1"));
    }

    [Fact]
    public void String_EscapedQuote_DoesNotEndTheString()
    {
        AssertTokens("\"a\\\"]\"", (TokenKind.Literal, "\"a\\\"]\""));
    }

    // ---- unterminated strings: the one thing the lexer rejects ----

    [Theory]
    [InlineData("\"")]
    [InlineData("\"abc")]
    [InlineData("\"abc\\\"")]
    [InlineData("\"abc\\")]
    [InlineData("\"\\")]
    [InlineData("\"\\u1234")]
    public void String_Unterminated_IsAnErrorAtItsStart(string source)
    {
        AssertUnterminated(source, 0, 0, 0);
    }

    [Theory]
    [InlineData("\"abc\ndef\"")]
    [InlineData("\"abc\r\ndef\"")]
    [InlineData("\"abc\rdef\"")]
    public void String_StopsAtLineBreak(string source)
    {
        AssertUnterminated(source, 0, 0, 0);
    }

    [Theory]
    [InlineData("\"a\\\nb\"")]
    [InlineData("\"a\\\r\nb\"")]
    [InlineData("\"a\\\rb\"")]
    public void String_EscapeBeforeLineBreak_IsUnterminated(string source)
    {
        AssertUnterminated(source, 0, 0, 0);
    }

    [Fact]
    public void String_Unterminated_IsReportedWhereItStartsOnALaterLine()
    {
        // "[" 0, "\r\n" 1-2, two spaces 3-4, the quote at offset 5.
        AssertUnterminated("[\r\n  \"abc", 5, 1, 2);
    }

    // ---- positions ----

    [Fact]
    public void Positions_FollowAllThreeLineEndings()
    {
        // Lex checks every token against an independent count; the second line starts after the
        // lone CR and the third after the LF.
        var tokens = Lex("[1,\r\n 2,\r3\n]");
        Assert.Equal(8, tokens.Count);
    }

    [Fact]
    public void Positions_AreOnTheTokenAfterSkippedWhitespace()
    {
        var lexer = new Lexer(new LookaheadReader("\n  ab"));
        var token = lexer.Next();
        Assert.Equal((3, 1, 2, 2), (token.Position.Offset, token.Position.Line, token.Position.Column, token.Content.Length));
    }

    // ---- whole documents ----

    [Fact]
    public void Document()
    {
        AssertTokens(
            "{ \"a\": [1, true, null],\r\n  \"b\": \"x\" }\n",
            (TokenKind.BraceOpen, "{"),
            (TokenKind.Literal, "\"a\""),
            (TokenKind.Colon, ":"),
            (TokenKind.BracketOpen, "["),
            (TokenKind.Literal, "1"),
            (TokenKind.Comma, ","),
            (TokenKind.Literal, "true"),
            (TokenKind.Comma, ","),
            (TokenKind.Literal, "null"),
            (TokenKind.BracketClose, "]"),
            (TokenKind.Comma, ","),
            (TokenKind.Literal, "\"b\""),
            (TokenKind.Colon, ":"),
            (TokenKind.Literal, "\"x\""),
            (TokenKind.BraceClose, "}"));
    }

    [Theory]
    [InlineData("{\"a\":1}")]
    [InlineData("[1,2,3")]
    [InlineData("\"unterminated")]
    [InlineData("{ \"a\": tru, @ }\r\n\"x\\\"")]
    [InlineData("1.2.3e--4 \"\t\" nul")]
    public void AnyInput_IsLexedOrRejectedAtAStringStart(string source)
    {
        // Either the whole source is lexed, which Lex checks, or an unterminated string is reported
        // at a position inside the source.
        try
        {
            Lex(source);
        }
        catch (FormattingException error)
        {
            Assert.InRange(error.Offset, 0, source.Length);
        }
    }
}
