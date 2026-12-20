using Groom.Core;
using Xunit;

namespace Groom.Tests;

public class FileFormatTests
{
    [Theory]
    [InlineData("a.json")]
    [InlineData("appsettings.Development.json")]
    [InlineData("/some/folder/a.JSON")]
    [InlineData("C:\\folder\\a.Json")]
    public void JsonFilesAreDetectedByExtension(string filename) =>
        Assert.Same(FileFormat.Json, FileFormat.FromFilename(filename));

    [Theory]
    [InlineData("a.txt")]
    [InlineData("json")]
    [InlineData("a.json.bak")]
    [InlineData("")]
    public void OtherFilesAreNotDetected(string filename) => Assert.Null(FileFormat.FromFilename(filename));

    [Theory]
    [InlineData("[1]", "\n")]
    [InlineData("[\n1]", "\n")]
    [InlineData("[\r\n1]", "\r\n")]
    [InlineData("[\r1]", "\r")]
    [InlineData("[\r\n1\n]\n", "\r\n")]
    [InlineData("[\n1\r\n]\r\n", "\n")]
    [InlineData("[1]\r\n", "\r\n")]
    public void AutoUsesTheFirstLineEndingOfTheSource(string source, string newLine) =>
        Assert.Equal($"[{newLine}  1{newLine}]{newLine}", FileFormat.Json.Format(source));

    [Fact]
    public void EveryFormatIsDetectedByEachOfItsExtensions()
    {
        Assert.Contains(FileFormat.Json, FileFormat.All);
        foreach (var format in FileFormat.All)
        {
            Assert.NotEmpty(format.Extensions);
            Assert.All(format.Extensions, extension => Assert.Same(format, FileFormat.FromFilename("a" + extension)));
        }
    }

    [Fact]
    public void JsonDefaultsToAnIndentOfTwo() => Assert.Equal(2, FileFormat.Json.DefaultOptions.IndentSize);

    [Fact]
    public void AnExplicitLineEndingWins() =>
        Assert.Equal(
            "[\n  1\n]\n",
            FileFormat.Json.Format("[\r\n1\r\n]", FileFormat.Json.DefaultOptions with { EndOfLine = EndOfLine.Lf }));
}
