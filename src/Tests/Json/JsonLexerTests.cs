using System;
using System.Collections.Generic;
using Groom.Json;
using Xunit;

namespace Groom.Tests;

public class JsonLexerTests
{
    // Lexes the whole source. Every test goes through here, so each one also checks that the tokens
    // are contiguous, cover the source exactly and stay inside it (no overrun, no gaps).
    private static List<(TokenKind Kind, string Text)> Lex(string source)
    {
        var lexer = new Lexer(source);
        var tokens = new List<(TokenKind, string)>();
        var expectedStart = 0;

        while (true)
        {
            Assert.True(tokens.Count <= source.Length + 1, "lexer does not make progress");

            var token = lexer.Next();
            Assert.Equal(expectedStart, token.Start);
            Assert.InRange(token.Start + token.Length, 0, source.Length);

            if (token.Kind == TokenKind.EndOfFile)
            {
                Assert.Equal(source.Length, token.Start);
                Assert.Equal(0, token.Length);
                tokens.Add((token.Kind, ""));
                return tokens;
            }

            Assert.True(token.Length > 0, "a token that is not EndOfFile must not be empty");
            tokens.Add((token.Kind, lexer.GetValue(token)));
            expectedStart += token.Length;
        }
    }

    private static void AssertTokens(string source, params (TokenKind Kind, string Text)[] expected)
    {
        var all = new List<(TokenKind, string)>(expected) { (TokenKind.EndOfFile, "") };
        Assert.Equal(all, Lex(source));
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
        var lexer = new Lexer("");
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
    [InlineData("true", "Boolean")]
    [InlineData("false", "Boolean")]
    [InlineData("null", "Null")]
    public void Literals(string source, string kind)
    {
        AssertTokens(source, (Enum.Parse<TokenKind>(kind), source));
    }

    [Theory]
    [InlineData("true", "Boolean")]
    [InlineData("false", "Boolean")]
    [InlineData("null", "Null")]
    public void Literals_EndAtAnyNonWordCharacter(string literal, string kind)
    {
        var expected = Enum.Parse<TokenKind>(kind);
        foreach (var next in new[] { ",", "]", "}", ":", " ", "\n", "@" })
        {
            // The trailing 1 makes sure the lexer looks at the character right after the literal,
            // not one position further.
            var tokens = Lex(literal + next + "1");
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
        Assert.DoesNotContain(Lex(source), t => t.Kind == TokenKind.Error);
    }

    [Theory]
    [InlineData("tru")]
    [InlineData("fals")]
    [InlineData("nul")]
    [InlineData("True")]
    [InlineData("NULL")]
    public void Literals_IncompleteOrWrongCase_AreErrors(string source)
    {
        Assert.Contains(Lex(source), t => t.Kind == TokenKind.Error);
    }

    [Theory]
    [InlineData("trueabc")]
    [InlineData("null1")]
    [InlineData("falsey")]
    public void Literals_FollowedByWordCharacters_AreOneError(string source)
    {
        AssertTokens(source, (TokenKind.Error, source));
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
        AssertTokens(source, (TokenKind.String, source));
    }

    [Fact]
    public void String_EndsAtClosingQuote()
    {
        AssertTokens(
            "\"a\":\"b\"",
            (TokenKind.String, "\"a\""),
            (TokenKind.Colon, ":"),
            (TokenKind.String, "\"b\""));
    }

    [Theory]
    [InlineData("\"")]
    [InlineData("\"abc")]
    [InlineData("\"abc\\\"")]
    public void String_Unterminated_IsErrorToEndOfInput(string source)
    {
        AssertTokens(source, (TokenKind.Error, source));
    }

    [Theory]
    [InlineData("\"abc\\")]
    [InlineData("\"\\")]
    public void String_EndingInBackslash_IsErrorWithinTheSource(string source)
    {
        AssertTokens(source, (TokenKind.Error, source));
    }

    [Theory]
    [InlineData("\"abc\ndef\"", "\"abc", "\n")]
    [InlineData("\"abc\r\ndef\"", "\"abc", "\r\n")]
    [InlineData("\"abc\rdef\"", "\"abc", "\r")]
    public void String_StopsAtLineBreak(string source, string errorText, string newLine)
    {
        var tokens = Lex(source);
        Assert.Equal((TokenKind.Error, errorText), tokens[0]);
        Assert.Equal((TokenKind.NewLine, newLine), tokens[1]);
    }

    [Theory]
    [InlineData("\"a\tb\"")]
    [InlineData("\"a\u0001b\"")]
    [InlineData("\"a\0b\"")]
    public void String_RawControlCharacter_IsOneErrorForTheWholeString(string source)
    {
        AssertTokens(source, (TokenKind.Error, source));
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
        AssertTokens(source, (TokenKind.String, source));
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
        AssertTokens(source, (TokenKind.String, source));
    }

    [Theory]
    [InlineData("\"\\q\"")]
    [InlineData("\"\\a\"")]
    [InlineData("\"\\0\"")]
    [InlineData("\"\\x41\"")]
    [InlineData("\"\\ \"")]
    [InlineData("\"\\U00e9\"")]
    [InlineData("\"\\u\"")]
    [InlineData("\"\\u1\"")]
    [InlineData("\"\\u12\"")]
    [InlineData("\"\\u123\"")]
    [InlineData("\"\\u12G4\"")]
    [InlineData("\"\\uZZZZ\"")]
    [InlineData("\"\\u 123\"")]
    [InlineData("\"a\\qb\\nc\"")]
    public void Escape_Invalid_IsOneErrorForTheWholeString(string source)
    {
        AssertTokens(source, (TokenKind.Error, source));
    }

    [Theory]
    [InlineData("\"\\q\" ,", "\"\\q\"")]
    [InlineData("\"\\u12\" ,", "\"\\u12\"")]
    [InlineData("\"\\u12G4\" ,", "\"\\u12G4\"")]
    [InlineData("\"\\x\\\"y\" ,", "\"\\x\\\"y\"")]
    public void Escape_Invalid_EndsAtTheClosingQuote(string source, string errorText)
    {
        var tokens = Lex(source);
        Assert.Equal((TokenKind.Error, errorText), tokens[0]);
        Assert.Equal((TokenKind.Whitespace, " "), tokens[1]);
        Assert.Equal((TokenKind.Comma, ","), tokens[2]);
    }

    [Theory]
    [InlineData("\"\\u")]
    [InlineData("\"\\u1")]
    [InlineData("\"\\u12")]
    [InlineData("\"\\u123")]
    [InlineData("\"\\u1234")]
    [InlineData("\"\\q")]
    public void Escape_AtEndOfInput_IsErrorWithinTheSource(string source)
    {
        AssertTokens(source, (TokenKind.Error, source));
    }

    [Theory]
    [InlineData("\"a\\\nb\"", "\"a\\", "\n")]
    [InlineData("\"a\\\r\nb\"", "\"a\\", "\r\n")]
    [InlineData("\"a\\\rb\"", "\"a\\", "\r")]
    [InlineData("\"\\u12\n\"", "\"\\u12", "\n")]
    public void Escape_BeforeLineBreak_StopsAtTheLineBreak(string source, string errorText, string newLine)
    {
        var tokens = Lex(source);
        Assert.Equal((TokenKind.Error, errorText), tokens[0]);
        Assert.Equal((TokenKind.NewLine, newLine), tokens[1]);
    }

    [Fact]
    public void Escape_BeforeNul_IsPartOfTheErrorString()
    {
        // A real NUL after a backslash is not the end of the input.
        AssertTokens("\"\\\0\"", (TokenKind.Error, "\"\\\0\""));
    }

    [Fact]
    public void Escape_EscapedBackslashBeforeClosingQuote_EndsTheString()
    {
        AssertTokens(
            "\"a\\\\\":1",
            (TokenKind.String, "\"a\\\\\""),
            (TokenKind.Colon, ":"),
            (TokenKind.Number, "1"));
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
    [InlineData("e5")]
    [InlineData("-e5")]
    [InlineData("1.5.2")]
    [InlineData("1e5.5")]
    [InlineData("1e5e5")]
    [InlineData("1-2")]
    [InlineData("1+2")]
    public void Numbers_Invalid_AreOneErrorForTheWholeRun(string source)
    {
        AssertTokens(source, (TokenKind.Error, source));
    }

    [Theory]
    [InlineData("-,", ",")]
    [InlineData("- ", " ")]
    [InlineData("-]", "]")]
    [InlineData("-}", "}")]
    [InlineData("-\n", "\n")]
    [InlineData("-\"", "\"")]
    public void Number_SignWithoutDigit_IsErrorEvenBeforeAnotherToken(string source, string rest)
    {
        var tokens = Lex(source);
        Assert.Equal((TokenKind.Error, "-"), tokens[0]);
        Assert.Equal(rest, tokens[1].Text);
    }

    [Theory]
    [InlineData("12abc")]
    [InlineData("0x1F")]
    [InlineData("1e5x")]
    [InlineData("-1a")]
    [InlineData("1.5f")]
    [InlineData("7true")]
    public void Number_FollowedByLetters_IsOneErrorForTheWholeWord(string source)
    {
        AssertTokens(source, (TokenKind.Error, source));
    }

    [Theory]
    [InlineData("else")]
    [InlineData("extra1")]
    [InlineData("E5x")]
    [InlineData("exp")]
    [InlineData("e")]
    [InlineData("E")]
    public void Word_StartingWithE_IsOneError(string source)
    {
        AssertTokens(source, (TokenKind.Error, source));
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
        AssertTokens(source, (TokenKind.Error, source));
    }

    [Fact]
    public void NulInTheMiddle_IsNotEndOfFile()
    {
        AssertTokens(
            "1\02",
            (TokenKind.Number, "1"),
            (TokenKind.Error, "\0"),
            (TokenKind.Number, "2"));
    }

    // ---- whole documents ----

    [Fact]
    public void Document()
    {
        AssertTokens(
            "{ \"a\": [1, true, null],\r\n  \"b\": \"x\" }\n",
            (TokenKind.BraceOpen, "{"),
            (TokenKind.Whitespace, " "),
            (TokenKind.String, "\"a\""),
            (TokenKind.Colon, ":"),
            (TokenKind.Whitespace, " "),
            (TokenKind.BracketOpen, "["),
            (TokenKind.Number, "1"),
            (TokenKind.Comma, ","),
            (TokenKind.Whitespace, " "),
            (TokenKind.Boolean, "true"),
            (TokenKind.Comma, ","),
            (TokenKind.Whitespace, " "),
            (TokenKind.Null, "null"),
            (TokenKind.BracketClose, "]"),
            (TokenKind.Comma, ","),
            (TokenKind.NewLine, "\r\n"),
            (TokenKind.Whitespace, "  "),
            (TokenKind.String, "\"b\""),
            (TokenKind.Colon, ":"),
            (TokenKind.Whitespace, " "),
            (TokenKind.String, "\"x\""),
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
    public void AnyInput_IsLexedWithoutGapsOrOverruns(string source)
    {
        Lex(source);
    }
}
