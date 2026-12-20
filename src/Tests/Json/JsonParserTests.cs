using System;
using System.Linq;
using Groom.Core;
using Groom.Json;
using Xunit;

namespace Groom.Tests.Json;

public class JsonParserTests
{
    // Writes the tree back without any whitespace, so a whole tree can be compared as one string.
    // Scalars and member names come from the source through their tokens.
    private static string Parse(string source)
    {
        var lexer = new Lexer(source);
        return Dump(Parser.Parse(source).Root, lexer);
    }

    private static string Dump(JsonNode node, Lexer lexer) => node switch
    {
        JsonObject o => "{" + string.Join(",", o.Members.Select(m => lexer.GetValue(m.Name) + ":" + Dump(m.Value, lexer))) + "}",
        JsonArray a => "[" + string.Join(",", a.Items.Select(i => Dump(i, lexer))) + "]",
        JsonScalar s => lexer.GetValue(s.Token),
    };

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
    [InlineData("{a:1}")]
    [InlineData("{1:2}")]
    [InlineData("{\"a\" 1}")]
    [InlineData("{\"a\",1}")]
    [InlineData("{\"a\"::1}")]
    [InlineData("{\"a\":}")]
    [InlineData("[\"a\":1]")]
    // more than one value
    [InlineData("1 2")]
    [InlineData("{} {}")]
    [InlineData("[],")]
    // things the lexer rejects
    [InlineData("tru")]
    [InlineData("01")]
    [InlineData("\"open")]
    [InlineData("['a']")]
    [InlineData("[1] // comment")]
    public void InvalidInputIsRejected(string source) => Assert.ThrowsAny<PositionedException>(() => Parser.Parse(source));

    [Theory]
    [InlineData("", 0)]
    [InlineData("[1", 2)]
    [InlineData("{\"a\":1", 6)]
    [InlineData("{\"a\":", 5)]
    public void AMissingEndIsReportedAtTheEnd(string source, int offset) =>
        Assert.Equal(offset, Assert.Throws<UnexpectedEndOfFileException>(() => Parser.Parse(source)).Offset);

    [Theory]
    [InlineData("[1 2]", 3, 1)]
    [InlineData("[1,]", 3, 1)]
    [InlineData("{\"a\" 1}", 5, 1)]
    [InlineData("{} {}", 3, 1)]
    public void AnUnexpectedTokenIsReportedWhereItIs(string source, int offset, int length)
    {
        var error = Assert.Throws<UnexpectedTokenException>(() => Parser.Parse(source));

        Assert.Equal(offset, error.Offset);
        Assert.Equal(length, error.Length);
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
        Assert.ThrowsAny<PositionedException>(() => Parser.Parse(Nested(513)));
    }

    // Deep enough to need a limit, shallow enough not to crash the test run without one.
    [Fact]
    public void ExcessiveNestingIsRejected() =>
        Assert.ThrowsAny<PositionedException>(() => Parser.Parse(new string('[', 1000) + new string(']', 1000)));

    [Theory]
    [InlineData("[1]", null)]
    [InlineData("\n[1]", EndOfLine.Lf)]
    [InlineData("[\r\n1\n]", EndOfLine.CrLf)]
    [InlineData("[\r1]", EndOfLine.Cr)]
    [InlineData("[1]\r\n", EndOfLine.CrLf)]
    public void TheFirstLineEndingIsReported(string source, EndOfLine? expected) =>
        Assert.Equal(expected, Parser.Parse(source).FirstEndOfLine);
}
