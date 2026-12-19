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
}
