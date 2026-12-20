using System;
using System.Collections.Generic;
using System.Linq;
using Groom.Core;
using Groom.Json;
using Xunit;

namespace Groom.Tests.Json;

public class JsonParserTests
{
    private readonly record struct Reported(DiagnosticSeverity Severity, int Offset, int Length);

    private static (JsonNode? Root, EndOfLine? EndOfLine, List<Reported> Diagnostics) Run(string source)
    {
        var diagnostics = new List<Reported>();
        var root = Parser.Parse(
            source,
            (severity, _, span) => diagnostics.Add(new Reported(severity, span.Offset, span.Length)),
            out var endOfLine);
        return (root, endOfLine, diagnostics);
    }

    // Writes the tree back without any whitespace, so a whole tree can be compared as one string.
    // Scalars and member names come from the source through their spans.
    private static string Parse(string source)
    {
        var (root, _, diagnostics) = Run(source);
        Assert.Empty(diagnostics);
        Assert.NotNull(root);
        return Dump(root, source);
    }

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

    // No tree, and the first thing reported as an error.
    private static Reported FirstError(string source)
    {
        var (root, _, diagnostics) = Run(source);
        Assert.Null(root);
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        return diagnostics.First(d => d.Severity == DiagnosticSeverity.Error);
    }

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
    [InlineData("\"open")]
    [InlineData("['a']")]
    [InlineData("[1] // comment")]
    public void InvalidInputIsRejected(string source) => FirstError(source);

    // Bad content in a sound structure is kept, with a warning.
    [Theory]
    [InlineData("01")]
    [InlineData("[1.]")]
    [InlineData("{\"a\":+1}")]
    [InlineData("\"a\tb\"")]
    [InlineData("{\"\\q\":1}")]
    public void BadContentIsAcceptedWithAWarning(string source)
    {
        var (root, _, diagnostics) = Run(source);

        Assert.NotNull(root);
        Assert.Equal(source, Dump(root, source));
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(diagnostics).Severity);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("[1", 2)]
    [InlineData("{\"a\":1", 6)]
    [InlineData("{\"a\":", 5)]
    public void AMissingEndIsReportedAtTheEnd(string source, int offset) =>
        Assert.Equal(new Reported(DiagnosticSeverity.Error, offset, 0), FirstError(source));

    [Theory]
    [InlineData("[1 2]", 3, 1)]
    [InlineData("[1,]", 3, 1)]
    [InlineData("{\"a\" 1}", 5, 1)]
    [InlineData("{} {}", 3, 1)]
    public void AnUnexpectedTokenIsReportedWhereItIs(string source, int offset, int length) =>
        Assert.Equal(new Reported(DiagnosticSeverity.Error, offset, length), FirstError(source));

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
        FirstError(Nested(513));
    }

    // Deep enough to need a limit, shallow enough not to crash the test run without one.
    [Fact]
    public void ExcessiveNestingIsRejected() => FirstError(new string('[', 1000) + new string(']', 1000));

    [Theory]
    [InlineData("[1]", null)]
    [InlineData("\n[1]", EndOfLine.Lf)]
    [InlineData("[\r\n1\n]", EndOfLine.CrLf)]
    [InlineData("[\r1]", EndOfLine.Cr)]
    [InlineData("[1]\r\n", EndOfLine.CrLf)]
    public void TheFirstLineEndingIsReported(string source, EndOfLine? expected) =>
        Assert.Equal(expected, Run(source).EndOfLine);
}
