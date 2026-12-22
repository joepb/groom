using System;
using System.Linq;
using Groom.Core;
using Groom.Json;
using Xunit;

namespace Groom.Tests.Json;

public class JsonParserTests
{
    private static JsonNode Run(string source, out EndOfLine? endOfLine)
    {
        var reader = new LookaheadReader(source);
        var root = new Parser(new Lexer(reader)).Parse();
        endOfLine = reader.DetectedEndOfLine;
        return root;
    }

    // Writes the tree back without any whitespace, so a whole tree can be compared as one string.
    // Scalars and member names come from the source through their spans.
    private static string Parse(string source) => Dump(Run(source, out _), source);

    private static string Dump(JsonNode node, string source)
    {
        string Text(Span span) => source.Substring(span.Offset, span.Length);

        return node switch
        {
            JsonObject o => "{" + string.Join(",", o.Members.Select(m => Text(m.Span) + ":" + Dump(m.Value, source))) + "}",
            JsonArray a => "[" + string.Join(",", a.Items.Select(i => Dump(i, source))) + "]",
            JsonScalar s => Text(s.Span),
        };
    }

    private static FormattingException Fails(string source) =>
        Assert.ThrowsAny<FormattingException>(() => Run(source, out _));

    // Scalars

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"text\"")]
    [InlineData("\"a\\\"b\\u0041\"")]
    [InlineData("0")]
    [InlineData("-1.50")]
    [InlineData("1E+5")]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("null")]
    public void AScalarIsAValidDocumentAndKeptAsWritten(string source) => Assert.Equal(source, Parse(source));

    // Groom does not check content, so whatever is not structure is a scalar.
    [Theory]
    [InlineData("01")]
    [InlineData("tru")]
    [InlineData("NaN")]
    [InlineData("\"a\tb\"")]
    [InlineData("\"\\q\"")]
    public void BadContentIsKeptAsWritten(string source) => Assert.Equal(source, Parse(source));

    [Theory]
    [InlineData("[01,tru]")]
    [InlineData("{\"a\":+1,\"b\":\"\\q\"}")]
    public void BadContentInsideContainersIsKept(string source) => Assert.Equal(source, Parse(source));

    // Arrays and objects

    [Theory]
    [InlineData("[]")]
    [InlineData("[1]")]
    [InlineData("[1,2,3]")]
    [InlineData("[\"a\",true,null]")]
    [InlineData("[[]]")]
    [InlineData("[[1],[2,[3]]]")]
    public void Arrays(string source) => Assert.Equal(source, Parse(source));

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"a\":1}")]
    [InlineData("{\"a\":1,\"b\":2}")]
    [InlineData("{\"a\":{}}")]
    [InlineData("{\"a\":{\"b\":[1,{\"c\":null}]}}")]
    [InlineData("[{},{\"a\":[]}]")]
    public void Objects(string source) => Assert.Equal(source, Parse(source));

    [Fact]
    public void MembersKeepTheirOrder() => Assert.Equal("{\"b\":1,\"a\":2}", Parse("{\"b\":1,\"a\":2}"));

    [Fact]
    public void DuplicateKeysAreAllKept() => Assert.Equal("{\"a\":1,\"a\":2}", Parse("{\"a\":1,\"a\":2}"));

    // Whitespace

    [Theory]
    [InlineData(" 1 ", "1")]
    [InlineData("\n\r\n\t[ ]\n", "[]")]
    [InlineData("{\n  \"a\" : [ 1 ,\n 2 ] ,\r\n \"b\" : { } \n}\n", "{\"a\":[1,2],\"b\":{}}")]
    public void WhitespaceIsIgnored(string source, string expected) => Assert.Equal(expected, Parse(source));

    // Invalid input

    [Theory]
    // nothing to parse
    [InlineData("")]
    [InlineData("  \n ")]
    // unclosed
    [InlineData("[")]
    [InlineData("[1")]
    [InlineData("[1,")]
    [InlineData("{")]
    [InlineData("{\"a\"")]
    [InlineData("{\"a\":")]
    [InlineData("{\"a\":1")]
    // wrong or unmatched closers
    [InlineData("]")]
    [InlineData("}")]
    [InlineData("[1}")]
    [InlineData("{\"a\":1]")]
    [InlineData("[]]")]
    // commas
    [InlineData("[,]")]
    [InlineData("[,1]")]
    [InlineData("[1,]")]
    [InlineData("[1,,2]")]
    [InlineData("[1 2]")]
    [InlineData("{,}")]
    [InlineData("{\"a\":1,}")]
    [InlineData("{\"a\":1 \"b\":2}")]
    // members
    [InlineData("{\"a\" 1}")]
    [InlineData("{\"a\",1}")]
    [InlineData("{\"a\"::1}")]
    [InlineData("{\"a\":}")]
    [InlineData("[\"a\":1]")]
    // more than one value
    [InlineData("1 2")]
    [InlineData("{} {}")]
    [InlineData("[],")]
    [InlineData("[1] // comment")]
    // a string right behind another value
    [InlineData("1\"a\"")]
    [InlineData("[1\"a\"]")]
    [InlineData("{\"k\":1\"a\"}")]
    [InlineData("{k\"a\":1}")]
    [InlineData("1\"a")]
    // the one thing the lexer rejects
    [InlineData("\"open")]
    [InlineData("[\"open]")]
    public void InvalidInputIsRejected(string source) => Fails(source);

    [Theory]
    [InlineData("", 0)]
    [InlineData("[1", 2)]
    [InlineData("{\"a\":1", 6)]
    [InlineData("{\"a\":", 5)]
    public void AMissingEndIsReportedAtTheEnd(string source, int offset) =>
        Assert.Equal(offset, Fails(source).Offset);

    [Theory]
    [InlineData("[1 2]", 3)]
    [InlineData("[1,]", 3)]
    [InlineData("{\"a\" 1}", 5)]
    [InlineData("{} {}", 3)]
    public void AnUnexpectedTokenIsReportedWhereItIs(string source, int offset) =>
        Assert.Equal(offset, Fails(source).Offset);

    [Fact]
    public void TheErrorCarriesLineAndColumn()
    {
        // The 2 is the first character that does not belong: line 1, column 4, both zero-based.
        var error = Fails("[\n  1 2]");

        Assert.Equal((6, 1, 4), (error.Offset, error.Line, error.Column));
    }

    [Fact]
    public void ALexerErrorSurfacesThroughTheParser()
    {
        var error = Fails("[1,\n  \"open]");

        Assert.Equal((1, 2), (error.Line, error.Column));
    }

    // Nesting

    [Fact]
    public void ModerateNestingIsAccepted()
    {
        var source = new string('[', 100) + new string(']', 100);

        Assert.Equal(source, Parse(source));
    }

    [Theory]
    [InlineData("[", "1", "]")]
    [InlineData("{\"a\":", "1", "}")]
    public void NestingIsLimitedTo512ArraysOrObjects(string open, string value, string close)
    {
        string Nested(int depth) =>
            string.Concat(Enumerable.Repeat(open, depth)) + value + string.Concat(Enumerable.Repeat(close, depth));

        Assert.Equal(Nested(512), Parse(Nested(512)));
        Fails(Nested(513));
    }

    // Deep enough to need a limit, shallow enough not to crash the test run without one.
    [Fact]
    public void ExcessiveNestingIsRejected() => Fails(new string('[', 1000) + new string(']', 1000));

    [Theory]
    [InlineData("[1]", null)]
    [InlineData("\n[1]", EndOfLine.Lf)]
    [InlineData("[\r\n1\n]", EndOfLine.CrLf)]
    [InlineData("[\r1]", EndOfLine.Cr)]
    [InlineData("[1]\r\n", EndOfLine.CrLf)]
    public void TheFirstLineEndingIsReported(string source, EndOfLine? expected)
    {
        Run(source, out var endOfLine);

        Assert.Equal(expected, endOfLine);
    }
}
