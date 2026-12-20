using System;
using System.Collections.Generic;
using System.Text;
using Groom.Core;
using Groom.Json;
using Xunit;

namespace Groom.Tests.Json;

public class JsonPrinterTests
{
    private static string Format(string source, int lineWidth = 120)
    {
        DiagnosticCallback fail = (_, message, _) => Assert.Fail(message);
        var root = Parser.Parse(source, fail, out _);
        Assert.NotNull(root);
        var doc = Printer.Print(root, source);

        return Renderer.Render(doc, new FormatOptions
        {
            MaxLineLength = lineWidth,
            IndentSize = 4,
            IndentStyle = IndentStyle.Space,
            EndOfLine = EndOfLine.Lf,
            InsertFinalNewline = false,
            TrimTrailingWhitespace = true
        });
    }

    // Every example goes through here, so each one is also checked for unchanged tokens, idempotence and
    // independence of the input's whitespace.
    private static void AssertFormats(string source, string expected, int lineWidth = 120)
    {
        var actual = Format(source, lineWidth);

        Assert.Equal(expected, actual);
        Assert.Equal(Tokens(source), Tokens(actual));
        Assert.Equal(expected, Format(actual, lineWidth));

        for (var seed = 0; seed < 20; seed++)
        {
            Assert.Equal(expected, Format(Perturb(source, seed), lineWidth));
        }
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

    // Replaces all whitespace between tokens with random whitespace. Seeded, so failures reproduce.
    private static string Perturb(string source, int seed)
    {
        string[] whitespace = ["", "", " ", "  ", "\t", "\n", "\n\n", "\r\n"];
        var random = new Random(seed);
        var result = new StringBuilder(whitespace[random.Next(whitespace.Length)]);

        foreach (var token in Tokens(source))
        {
            result.Append(token).Append(whitespace[random.Next(whitespace.Length)]);
        }

        return result.ToString();
    }

    // JSON-001: below the root, up to 4 direct items stay on one line if they fit

    [Fact]
    public void Json001_SmallContainersStayOnOneLine() => AssertFormats(
        """[{"a":1},{"b":[1,2,3,4]}]""",
        """
        [
            { "a": 1 },
            { "b": [1, 2, 3, 4] }
        ]
        """);

    [Fact]
    public void Json001_AnObjectWithFourMembersStaysOnOneLine() => AssertFormats(
        """[{"a":1,"b":2,"c":3,"d":4}]""",
        """
        [
            { "a": 1, "b": 2, "c": 3, "d": 4 }
        ]
        """);

    [Fact]
    public void Json001_AContainerExactlyAsWideAsTheLineStaysOnOneLine() => AssertFormats(
        "[[111111,222222]]",
        """
        [
            [111111, 222222]
        ]
        """,
        lineWidth: 20);

    [Fact]
    public void Json001_AContainerThatDoesNotFitBreaks() => AssertFormats(
        "[[111111,222222]]",
        """
        [
            [
                111111,
                222222
            ]
        ]
        """,
        lineWidth: 19);

    [Fact]
    public void Json001_TheFollowingCommaCountsTowardsTheWidth() => AssertFormats(
        "[[111111,222222],0]",
        """
        [
            [
                111111,
                222222
            ],
            0
        ]
        """,
        lineWidth: 20);

    // JSON-002: 5 or more items always break, and so does everything around them

    [Fact]
    public void Json002_AnArrayWithFiveItemsBreaks() => AssertFormats(
        "[[1,2,3,4,5]]",
        """
        [
            [
                1,
                2,
                3,
                4,
                5
            ]
        ]
        """);

    [Fact]
    public void Json002_AnObjectWithFiveMembersBreaks() => AssertFormats(
        """[{"a":1,"b":2,"c":3,"d":4,"e":5}]""",
        """
        [
            {
                "a": 1,
                "b": 2,
                "c": 3,
                "d": 4,
                "e": 5
            }
        ]
        """);

    [Fact]
    public void Json002_ABrokenChildBreaksEveryParentButNotItsSiblings() => AssertFormats(
        """{"a":[{"b":[1,2,3,4,5]},[6]]}""",
        """
        {
            "a": [
                {
                    "b": [
                        1,
                        2,
                        3,
                        4,
                        5
                    ]
                },
                [6]
            ]
        }
        """);

    // JSON-003: a non-empty root is always expanded

    [Fact]
    public void Json003_ASmallRootObjectIsExpanded() => AssertFormats(
        """{"Logging":{"Level":"Debug"}}""",
        """
        {
            "Logging": { "Level": "Debug" }
        }
        """);

    [Fact]
    public void Json003_ASmallRootArrayIsExpanded() => AssertFormats(
        "[1,2]",
        """
        [
            1,
            2
        ]
        """);

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("1")]
    [InlineData("\"text\"")]
    public void Json003_AnEmptyOrScalarRootIsOneLine(string source) => AssertFormats(source, source);

    // JSON-004: spaces inside braces, none inside brackets

    [Fact]
    public void Json004_Spacing() => AssertFormats(
        """{ "a" :[ 1 , {"b":2} ] , "c" : { } , "d" : [ ] }""",
        """
        {
            "a": [1, { "b": 2 }],
            "c": {},
            "d": []
        }
        """);

    // JSON-005: blank lines are removed

    [Fact]
    public void Json005_BlankLinesAreRemoved() => AssertFormats(
        "\n\n{\n\n\"a\": 1,\n\n\n\"b\": [\n\n2\n\n]\n\n}\n\n",
        """
        {
            "a": 1,
            "b": [2]
        }
        """);

    // JSON-006: scalars are printed as written

    [Fact]
    public void Json006_ScalarsAreKeptAsWritten() => AssertFormats(
        """["a\u0041\/b",-0,1.50,1E+5,"  spaced  ",true,false,null]""",
        """
        [
            "a\u0041\/b",
            -0,
            1.50,
            1E+5,
            "  spaced  ",
            true,
            false,
            null
        ]
        """);
}
