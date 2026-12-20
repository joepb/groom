using System;
using System.Collections.Generic;
using Groom.Core;
using Groom.Json;
using Xunit;

namespace Groom.Tests.Json;

public class JsonLexerTests
{
    private readonly record struct Reported(DiagnosticSeverity Severity, int Offset, int Length);

    // Lexes the whole source. Every test goes through here, so each one also checks that the tokens
    // are contiguous, cover the source exactly and stay inside it (no overrun, no gaps), and that
    // lines and columns agree with the offsets.
    private static (List<(TokenKind Kind, string Text)> Tokens, List<Reported> Diagnostics) Lex(string source)
    {
        var diagnostics = new List<Reported>();
        var lexer = new Lexer(source, (severity, _, span) =>
        {
            Assert.Equal(LineAndColumn(source, span.Offset), (span.Line, span.Column));
            diagnostics.Add(new Reported(severity, span.Offset, span.Length));
        });
        var tokens = new List<(TokenKind, string)>();
        var expectedStart = 0;

        while (true)
        {
            Assert.True(tokens.Count <= source.Length + 1, "lexer does not make progress");

            var token = lexer.Next();
            var span = token.Span;
            Assert.Equal(expectedStart, span.Offset);
            Assert.InRange(span.Offset + span.Length, 0, source.Length);
            Assert.Equal(LineAndColumn(source, span.Offset), (span.Line, span.Column));

            if (token.Kind == TokenKind.EndOfFile)
            {
                Assert.Equal(source.Length, span.Offset);
                Assert.Equal(0, span.Length);
                tokens.Add((token.Kind, ""));
                return (tokens, diagnostics);
            }

            Assert.True(span.Length > 0, "a token that is not EndOfFile must not be empty");
            tokens.Add((token.Kind, source.Substring(span.Offset, span.Length)));
            expectedStart += span.Length;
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

    // Lexes without any diagnostic.
    private static void AssertTokens(string source, params (TokenKind Kind, string Text)[] expected)
    {
        var all = new List<(TokenKind, string)>(expected) { (TokenKind.EndOfFile, "") };
        var (tokens, diagnostics) = Lex(source);
        Assert.Empty(diagnostics);
        Assert.Equal(all, tokens);
    }

    // The whole source is one token, with one diagnostic.
    private static void AssertOneToken(
        string source, TokenKind kind, DiagnosticSeverity severity, int offset, int length)
    {
        var (tokens, diagnostics) = Lex(source);
        Assert.Equal([(kind, source), (TokenKind.EndOfFile, "")], tokens);
        Assert.Equal(new Reported(severity, offset, length), Assert.Single(diagnostics));
    }

    private static void AssertUnknown(string source) =>
        AssertOneToken(source, TokenKind.Error, DiagnosticSeverity.Error, 0, source.Length);

    private static void AssertBadNumber(string source) =>
        AssertOneToken(source, TokenKind.Number, DiagnosticSeverity.Warning, 0, source.Length);

    private static void AssertUnterminated(string source) =>
        AssertOneToken(source, TokenKind.Error, DiagnosticSeverity.Error, 0, source.Length);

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
        var lexer = new Lexer("", (_, message, _) => Assert.Fail(message));
        Assert.Equal(TokenKind.EndOfFile, lexer.Next().Kind);
        Assert.Equal(TokenKind.EndOfFile, lexer.Next().Kind);
    }

    // ---- whitespace and newlines ----

    [Theory]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData("   ")]
    [InlineData(" \t \t")]
    public void Whitespace_IsOneToken(string source)
    {
        AssertTokens(source, (TokenKind.Whitespace, source));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void NewLine_IsOneToken(string source)
    {
        AssertTokens(source, (TokenKind.NewLine, source));
    }

    [Fact]
    public void NewLines_AreSeparateTokens()
    {
        AssertTokens(
            "\r\n\r\n",
            (TokenKind.NewLine, "\r\n"),
            (TokenKind.NewLine, "\r\n"));
        AssertTokens(
            "\n\r",
            (TokenKind.NewLine, "\n"),
            (TokenKind.NewLine, "\r"));
        AssertTokens(
            "\r\r\n",
            (TokenKind.NewLine, "\r"),
            (TokenKind.NewLine, "\r\n"));
    }

    [Fact]
    public void WhitespaceAndNewLines_Alternate()
    {
        AssertTokens(
            " \t\n  \r\n",
            (TokenKind.Whitespace, " \t"),
            (TokenKind.NewLine, "\n"),
            (TokenKind.Whitespace, "  "),
            (TokenKind.NewLine, "\r\n"));
    }

    // ---- literals ----

    [Theory]
    [InlineData("true", "True")]
    [InlineData("false", "False")]
    [InlineData("null", "Null")]
    public void Literals(string source, string kind)
    {
        AssertTokens(source, (Enum.Parse<TokenKind>(kind), source));
    }

    [Theory]
    [InlineData("true", "True")]
    [InlineData("false", "False")]
    [InlineData("null", "Null")]
    public void Literals_EndAtAnyNonWordCharacter(string literal, string kind)
    {
        var expected = Enum.Parse<TokenKind>(kind);
        foreach (var next in new[] { ",", "]", "}", ":", " ", "\n" })
        {
            // The trailing 1 makes sure the lexer looks at the character right after the literal,
            // not one position further.
            var (tokens, diagnostics) = Lex(literal + next + "1");
            Assert.Empty(diagnostics);
            Assert.Equal((expected, literal), tokens[0]);
            Assert.Equal(next, tokens[1].Text);
        }
    }

    [Theory]
    [InlineData("[true,1]")]
    [InlineData("[false,1]")]
    [InlineData("[null,1]")]
    [InlineData("{\"a\":true,\"b\":1}")]
    public void Literals_BeforeNumbersAndStrings(string source)
    {
        Assert.Empty(Lex(source).Diagnostics);
    }

    [Theory]
    [InlineData("tru")]
    [InlineData("fals")]
    [InlineData("nul")]
    [InlineData("True")]
    [InlineData("NULL")]
    public void Literals_IncompleteOrWrongCase_AreErrors(string source)
    {
        AssertUnknown(source);
    }

    [Theory]
    [InlineData("trueabc")]
    [InlineData("null1")]
    [InlineData("falsey")]
    public void Literals_FollowedByWordCharacters_AreOneError(string source)
    {
        AssertUnknown(source);
    }

    // ---- strings ----

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"abc\"")]
    [InlineData("\"a b\"")]
    [InlineData("\"é€😀\"")]
    [InlineData("\"a\\\"b\"")]
    [InlineData("\"a\\\\\"")]
    [InlineData("\"\\/\\b\\f\\n\\r\\t\"")]
    [InlineData("\"\\u00e9\"")]
    [InlineData("\"\\uD83D\\uDE00\"")]
    public void Strings_Valid(string source)
    {
        AssertTokens(source, (TokenKind.QuotedString, source));
    }

    [Fact]
    public void String_EndsAtClosingQuote()
    {
        AssertTokens(
            "\"a\":\"b\"",
            (TokenKind.QuotedString, "\"a\""),
            (TokenKind.Colon, ":"),
            (TokenKind.QuotedString, "\"b\""));
    }

    [Theory]
    [InlineData("\"")]
    [InlineData("\"abc")]
    [InlineData("\"abc\\\"")]
    public void String_Unterminated_IsErrorToEndOfInput(string source)
    {
        AssertUnterminated(source);
    }

    [Theory]
    [InlineData("\"abc\\")]
    [InlineData("\"\\")]
    public void String_EndingInBackslash_IsErrorWithinTheSource(string source)
    {
        AssertUnterminated(source);
    }

    [Theory]
    [InlineData("\"abc\ndef\"", 4)]
    [InlineData("\"abc\r\ndef\"", 4)]
    [InlineData("\"abc\rdef\"", 4)]
    public void String_StopsAtLineBreak(string source, int length)
    {
        var (tokens, diagnostics) = Lex(source);
        Assert.Equal((TokenKind.Error, source[..length]), tokens[0]);
        Assert.Equal(new Reported(DiagnosticSeverity.Error, 0, length), diagnostics[0]);
    }

    [Theory]
    [InlineData("\"a\tb\"")]
    [InlineData("\"a\u0001b\"")]
    [InlineData("\"a\0b\"")]
    public void String_RawControlCharacter_IsAWarning(string source)
    {
        AssertOneToken(source, TokenKind.QuotedString, DiagnosticSeverity.Warning, 2, 1);
    }

    // ---- string escapes ----

    [Theory]
    [InlineData("\"\\\"\"")]
    [InlineData("\"\\\\\"")]
    [InlineData("\"\\/\"")]
    [InlineData("\"\\b\"")]
    [InlineData("\"\\f\"")]
    [InlineData("\"\\n\"")]
    [InlineData("\"\\r\"")]
    [InlineData("\"\\t\"")]
    public void Escape_Simple_IsValid(string source)
    {
        AssertTokens(source, (TokenKind.QuotedString, source));
    }

    [Theory]
    [InlineData("\"\\u0000\"")]
    [InlineData("\"\\u00e9\"")]
    [InlineData("\"\\u00E9\"")]
    [InlineData("\"\\uabcd\"")]
    [InlineData("\"\\uABCD\"")]
    [InlineData("\"\\uaBcD\"")]
    [InlineData("\"\\uFFFF\"")]
    [InlineData("\"\\u0041BC\"")]
    [InlineData("\"\\uD83D\\uDE00\"")]
    [InlineData("\"\\\\u12\"")]
    public void Escape_Unicode_IsValid(string source)
    {
        AssertTokens(source, (TokenKind.QuotedString, source));
    }

    [Theory]
    [InlineData("\"\\q\"", 1, 2)]
    [InlineData("\"\\a\"", 1, 2)]
    [InlineData("\"\\0\"", 1, 2)]
    [InlineData("\"\\x41\"", 1, 2)]
    [InlineData("\"\\ \"", 1, 2)]
    [InlineData("\"\\U00e9\"", 1, 2)]
    [InlineData("\"\\u\"", 1, 3)]
    [InlineData("\"\\u1\"", 1, 4)]
    [InlineData("\"\\u12\"", 1, 5)]
    [InlineData("\"\\u123\"", 1, 6)]
    [InlineData("\"\\u12G4\"", 1, 5)]
    [InlineData("\"\\uZZZZ\"", 1, 3)]
    [InlineData("\"\\u 123\"", 1, 3)]
    [InlineData("\"a\\qb\\nc\"", 2, 2)]
    public void Escape_Invalid_IsAWarning(string source, int offset, int length)
    {
        AssertOneToken(source, TokenKind.QuotedString, DiagnosticSeverity.Warning, offset, length);
    }

    [Theory]
    [InlineData("\"\\u", 2)]
    [InlineData("\"\\u1", 3)]
    [InlineData("\"\\u12", 4)]
    [InlineData("\"\\u123", 5)]
    [InlineData("\"\\q", 2)]
    public void Escape_CutOffByEndOfInput_IsReportedBeforeTheUnterminatedString(string source, int length)
    {
        var (tokens, diagnostics) = Lex(source);
        Assert.Equal((TokenKind.Error, source), tokens[0]);
        Assert.Equal(
            [
                new Reported(DiagnosticSeverity.Warning, 1, length),
                new Reported(DiagnosticSeverity.Error, 0, source.Length),
            ],
            diagnostics);
    }

    [Fact]
    public void Escape_CompleteButUnterminated_IsAnUnterminatedString()
    {
        AssertUnterminated("\"\\u1234");
    }

    [Theory]
    [InlineData("\"a\\\nb\"")]
    [InlineData("\"a\\\r\nb\"")]
    [InlineData("\"a\\\rb\"")]
    public void Escape_BeforeLineBreak_IsAnUnterminatedString(string source)
    {
        var (tokens, diagnostics) = Lex(source);
        Assert.Equal((TokenKind.Error, source[..3]), tokens[0]);
        Assert.Equal(new Reported(DiagnosticSeverity.Error, 0, 3), diagnostics[0]);
    }

    [Fact]
    public void Escape_UnicodeCutOffByLineBreak_IsReportedBeforeTheUnterminatedString()
    {
        var (_, diagnostics) = Lex("\"\\u12\n\"");
        Assert.Equal(new Reported(DiagnosticSeverity.Warning, 1, 4), diagnostics[0]);
        Assert.Equal(new Reported(DiagnosticSeverity.Error, 0, 5), diagnostics[1]);
    }

    [Fact]
    public void Escape_BeforeNul_IsAnInvalidEscape()
    {
        // A real NUL after a backslash is not the end of the input.
        AssertOneToken("\"\\\0\"", TokenKind.QuotedString, DiagnosticSeverity.Warning, 1, 2);
    }

    [Fact]
    public void Escape_EscapedBackslashBeforeClosingQuote_EndsTheString()
    {
        AssertTokens(
            "\"a\\\\\":1",
            (TokenKind.QuotedString, "\"a\\\\\""),
            (TokenKind.Colon, ":"),
            (TokenKind.Number, "1"));
    }

    [Fact]
    public void Diagnostic_InAStringOnALaterLine_HasThatLine()
    {
        // Lex checks the line and column of every diagnostic against its offset.
        var (_, diagnostics) = Lex("[\r\n  \"a\tb\",\r  \"\\q\"\n]");
        Assert.Equal(2, diagnostics.Count);
    }

    // ---- numbers ----

    [Theory]
    [InlineData("0")]
    [InlineData("-0")]
    [InlineData("7")]
    [InlineData("12")]
    [InlineData("-5")]
    [InlineData("10")]
    [InlineData("1.5")]
    [InlineData("0.5")]
    [InlineData("-0.5")]
    [InlineData("1e5")]
    [InlineData("1E5")]
    [InlineData("1e+5")]
    [InlineData("1e-5")]
    [InlineData("0e0")]
    [InlineData("-0.5e-3")]
    [InlineData("1.0E10")]
    [InlineData("123456789012345678901234567890")]
    public void Numbers_Valid(string source)
    {
        AssertTokens(source, (TokenKind.Number, source));
    }

    [Theory]
    [InlineData("00")]
    [InlineData("01")]
    [InlineData("-01")]
    [InlineData("1.")]
    [InlineData("-")]
    [InlineData("1e")]
    [InlineData("1E")]
    [InlineData("1e+")]
    [InlineData("1e-")]
    [InlineData("+1")]
    [InlineData(".5")]
    [InlineData("-.5")]
    [InlineData("-e5")]
    [InlineData("1.5.2")]
    [InlineData("1e5.5")]
    [InlineData("1e5e5")]
    [InlineData("1-2")]
    [InlineData("1+2")]
    public void Numbers_Invalid_AreOneWarningForTheWholeRun(string source)
    {
        AssertBadNumber(source);
    }

    [Theory]
    [InlineData("-,")]
    [InlineData("- ")]
    [InlineData("-]")]
    [InlineData("-}")]
    [InlineData("-\n")]
    [InlineData("-\"")]
    public void Number_SignWithoutDigit_IsAWarningEvenBeforeAnotherToken(string source)
    {
        var (tokens, diagnostics) = Lex(source);
        Assert.Equal((TokenKind.Number, "-"), tokens[0]);
        Assert.Equal(new Reported(DiagnosticSeverity.Warning, 0, 1), diagnostics[0]);
    }

    [Theory]
    [InlineData("12abc")]
    [InlineData("0x1F")]
    [InlineData("1e5x")]
    [InlineData("-1a")]
    [InlineData("1.5f")]
    [InlineData("7true")]
    public void Number_FollowedByLetters_IsOneWarningForTheWholeWord(string source)
    {
        AssertBadNumber(source);
    }

    [Theory]
    [InlineData("e5")]
    [InlineData("else")]
    [InlineData("extra1")]
    [InlineData("E5x")]
    [InlineData("exp")]
    [InlineData("e")]
    [InlineData("E")]
    public void Word_StartingWithE_IsOneError(string source)
    {
        AssertUnknown(source);
    }

    [Fact]
    public void Number_EndsAtNextToken()
    {
        AssertTokens(
            "[1,-2.5e3]",
            (TokenKind.BracketOpen, "["),
            (TokenKind.Number, "1"),
            (TokenKind.Comma, ","),
            (TokenKind.Number, "-2.5e3"),
            (TokenKind.BracketClose, "]"));
    }

    // ---- other input ----

    [Theory]
    [InlineData("@")]
    [InlineData("#")]
    [InlineData("\0")]
    [InlineData("'")]
    [InlineData("/")]
    public void UnknownCharacter_IsOneCharacterError(string source)
    {
        AssertUnknown(source);
    }

    [Fact]
    public void NulInTheMiddle_IsAnErrorNotTheEndOfFile()
    {
        var (tokens, diagnostics) = Lex("1\02");
        Assert.Equal((TokenKind.Error, "\0"), tokens[1]);
        Assert.Equal((TokenKind.Number, "2"), tokens[2]);
        Assert.Equal(new Reported(DiagnosticSeverity.Error, 1, 1), Assert.Single(diagnostics));
    }

    // ---- whole documents ----

    [Fact]
    public void Document()
    {
        AssertTokens(
            "{ \"a\": [1, true, null],\r\n  \"b\": \"x\" }\n",
            (TokenKind.BraceOpen, "{"),
            (TokenKind.Whitespace, " "),
            (TokenKind.QuotedString, "\"a\""),
            (TokenKind.Colon, ":"),
            (TokenKind.Whitespace, " "),
            (TokenKind.BracketOpen, "["),
            (TokenKind.Number, "1"),
            (TokenKind.Comma, ","),
            (TokenKind.Whitespace, " "),
            (TokenKind.True, "true"),
            (TokenKind.Comma, ","),
            (TokenKind.Whitespace, " "),
            (TokenKind.Null, "null"),
            (TokenKind.BracketClose, "]"),
            (TokenKind.Comma, ","),
            (TokenKind.NewLine, "\r\n"),
            (TokenKind.Whitespace, "  "),
            (TokenKind.QuotedString, "\"b\""),
            (TokenKind.Colon, ":"),
            (TokenKind.Whitespace, " "),
            (TokenKind.QuotedString, "\"x\""),
            (TokenKind.Whitespace, " "),
            (TokenKind.BraceClose, "}"),
            (TokenKind.NewLine, "\n"));
    }

    [Theory]
    [InlineData("{\"a\":1}")]
    [InlineData("[1,2,3")]
    [InlineData("\"unterminated")]
    [InlineData("{ \"a\": tru, @ }\r\n\"x\\\"")]
    [InlineData("1.2.3e--4 \"\t\" nul")]
    public void AnyInput_IsLexedCompletely(string source)
    {
        var (_, diagnostics) = Lex(source);
        Assert.All(diagnostics, d => Assert.InRange(d.Offset + d.Length, 0, source.Length));
    }
}
