using Groom.Core;
using Xunit;

namespace Groom.Tests;

public class FormatsTests
{
    private static string Format(string source, FormatOptions? options = null) =>
        Formats.Json.Format(source, options ?? Formats.Json.DefaultOptions);

    [Theory]
    [InlineData("a.json")]
    [InlineData("appsettings.Development.json")]
    [InlineData("/some/folder/a.JSON")]
    [InlineData("C:\\folder\\a.Json")]
    public void JsonFilesAreDetectedByExtension(string filename) =>
        Assert.Same(Formats.Json, Formats.FromFilename(filename));

    [Theory]
    [InlineData("a.txt")]
    [InlineData("json")]
    [InlineData("a.json.bak")]
    [InlineData("")]
    public void OtherFilesAreNotDetected(string filename) => Assert.Null(Formats.FromFilename(filename));

    [Theory]
    [InlineData("[1]", "\n")]
    [InlineData("[\n1]", "\n")]
    [InlineData("[\r\n1]", "\r\n")]
    [InlineData("[\r1]", "\r")]
    [InlineData("[\r\n1\n]\n", "\r\n")]
    [InlineData("[\n1\r\n]\r\n", "\n")]
    [InlineData("[1]\r\n", "\r\n")]
    public void AutoUsesTheFirstLineEndingOfTheSource(string source, string newLine) =>
        Assert.Equal($"[{newLine}  1{newLine}]{newLine}", Format(source));

    [Fact]
    public void EveryFormatIsDetectedByEachOfItsExtensions()
    {
        Assert.Contains(Formats.Json, Formats.All);
        foreach (var format in Formats.All)
        {
            Assert.NotEmpty(format.Extensions);
            Assert.All(format.Extensions, extension => Assert.Same(format, Formats.FromFilename("a" + extension)));
        }
    }

    [Fact]
    public void BadContentIsFormattedAsWritten() =>
        Assert.Equal("[\n  01,\n  tru,\n  \"\\q\"\n]\n", Format("[01,tru,\"\\q\"]"));

    [Fact]
    public void BadStructureThrowsWithAPosition()
    {
        var error = Assert.ThrowsAny<FormattingException>(() => Format("[\n  1 2]"));

        Assert.Equal((1, 4), (error.Line, error.Column));
    }

    [Fact]
    public void JsonDefaultsToAnIndentOfTwo() => Assert.Equal(2, Formats.Json.DefaultOptions.IndentSize);

    [Fact]
    public void AnExplicitLineEndingWins() =>
        Assert.Equal(
            "[\n  1\n]\n",
            Format("[\r\n1\r\n]", Formats.Json.DefaultOptions with { EndOfLine = EndOfLine.Lf }));
}
