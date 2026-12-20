using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Groom.Core;
using Groom.Json;
using Xunit;

namespace Groom.Tests.Json;

// The formatter does not verify its own output, so these tests stand in for that: many generated documents,
// each checked for unchanged tokens, idempotence and independence of the input's whitespace.
public class JsonFormatterTests
{
    private const int Documents = 500;

    private static readonly string[] Scalars =
    [
        "0", "-0", "1", "-12.50", "1E+5", "2e-3", "123456789012345678901234567890", "true", "false", "null",
        "\"\"", "\"a\"", "\"  spaced  \"", "\"{[,:]}\"", "\"a\\\"b\"", "\"\\\\\"", "\"\\n\\t\"", "\"\\u0041\"",
        "\"héllo\"", "\"a rather long string that does not fit on a narrow line\"",
    ];

    private static readonly string[] Whitespace = ["", "", " ", "  ", "\t", "\n", "\n\n", "\r\n"];

    private static string Format(string source, int lineWidth, EndOfLine endOfLine = EndOfLine.Lf)
    {
        var options = new FormatOptions
        {
            MaxLineLength = lineWidth,
            IndentSize = 4,
            IndentStyle = IndentStyle.Space,
            EndOfLine = endOfLine,
            InsertFinalNewline = true,
            TrimTrailingWhitespace = true,
        };

        Assert.True(new JsonFormatter().TryFormat(source, options, (_, message, _) => Assert.Fail(message), out var output));
        return output;
    }

    private static string Generate(Random random, int depth)
    {
        var kind = depth >= 5 ? 0 : random.Next(depth == 0 ? 1 : 0, 3);
        if (kind == 0)
        {
            return Scalars[random.Next(Scalars.Length)];
        }

        var items = Enumerable.Range(0, random.Next(8)).Select(i =>
            (kind == 1 ? $"\"key{i}\":" : "") + Generate(random, depth + 1));

        return kind == 1 ? "{" + string.Join(",", items) + "}" : "[" + string.Join(",", items) + "]";
    }

    private static List<string> Tokens(string source)
    {
        var lexer = new Lexer(source, (_, message, _) => Assert.Fail(message));
        var tokens = new List<string>();

        for (var token = lexer.Next(); token.Kind != TokenKind.EndOfFile; token = lexer.Next())
        {
            if (token.Kind is not (TokenKind.Whitespace or TokenKind.NewLine))
            {
                tokens.Add(source.Substring(token.Span.Offset, token.Span.Length));
            }
        }

        return tokens;
    }

    private static string Perturb(string source, Random random)
    {
        var result = new StringBuilder(Whitespace[random.Next(Whitespace.Length)]);
        foreach (var token in Tokens(source))
        {
            result.Append(token).Append(Whitespace[random.Next(Whitespace.Length)]);
        }

        return result.ToString();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    [InlineData(40)]
    [InlineData(120)]
    public void GeneratedDocumentsKeepTheirTokensAndFormatStably(int lineWidth)
    {
        for (var seed = 0; seed < Documents; seed++)
        {
            var random = new Random(seed);
            var source = Generate(random, 0);

            var output = Format(source, lineWidth);

            // The source is in the message so a failure can be copied into a test of its own.
            Assert.True(Tokens(source).SequenceEqual(Tokens(output)), $"seed {seed} changed tokens: {source}");
            Assert.True(output == Format(output, lineWidth), $"seed {seed} is not idempotent: {source}");
            Assert.True(output == Format(Perturb(source, random), lineWidth), $"seed {seed} depends on whitespace: {source}");
        }
    }

    [Fact]
    public void TheLineWidthOptionIsUsed() =>
        Assert.Equal("[\n    [\n        111111,\n        222222\n    ]\n]\n", Format("[[111111,222222]]", lineWidth: 19));

    [Fact]
    public void TheEndOfLineOptionIsUsed() =>
        Assert.Equal("[\r\n    1\r\n]\r\n", Format("[1]", lineWidth: 80, endOfLine: EndOfLine.CrLf));
}
