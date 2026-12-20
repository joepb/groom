using Groom.Cli;
using Xunit;

namespace Groom.Tests.Cli;

public class IgnoreFileTests
{
    [Theory]
    [InlineData("a.json", "a.json", true)]
    [InlineData("a.json", "x/y/a.json", true)]
    [InlineData("a.json", "ba.json", false)]
    [InlineData("/a.json", "x/a.json", false)]
    [InlineData("x/a.json", "x/a.json", true)]
    [InlineData("x/a.json", "y/x/a.json", false)]
    [InlineData("*.json", "x/a.json", true)]
    [InlineData("x/*.json", "x/y/a.json", false)]
    [InlineData("?.json", "ab.json", false)]
    [InlineData("**/x", "a/b/x", true)]
    [InlineData("a/**/x", "a/x", true)]
    [InlineData("a/**/x", "a/b/c/x", true)]
    [InlineData("a/**", "a/b/c", true)]
    [InlineData("a/**", "a", false)]
    [InlineData("a**b", "a/b", false)]
    [InlineData("[ab].json", "b.json", true)]
    [InlineData("[!ab].json", "b.json", false)]
    [InlineData("[0-9].json", "7.json", true)]
    [InlineData("\\#a", "#a", true)]
    [InlineData("\\!a", "!a", true)]
    [InlineData("a.json   ", "a.json", true)]
    [InlineData("a+(b).json", "a+(b).json", true)]
    [InlineData("# a", "# a", false)]
    [InlineData("[z-a]", "z", false)]
    public void PatternsFollowGit(string pattern, string path, bool excluded) =>
        Assert.Equal(excluded, IgnoreFile.Parse([pattern]).Match(path, isDirectory: false) is { Negated: false });

    [Fact]
    public void ATrailingSlashMatchesFoldersOnly()
    {
        var file = IgnoreFile.Parse(["bin/"]);

        Assert.NotNull(file.Match("x/bin", isDirectory: true));
        Assert.Null(file.Match("x/bin", isDirectory: false));
    }

    [Fact]
    public void TheLastMatchingLineWins()
    {
        var file = IgnoreFile.Parse(["*.json", "!a.json"]);

        Assert.Equal("!a.json", file.Match("a.json", isDirectory: false)?.Line);
        Assert.Equal("*.json", file.Match("b.json", isDirectory: false)?.Line);
    }
}
