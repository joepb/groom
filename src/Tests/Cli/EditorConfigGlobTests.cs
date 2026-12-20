using Groom.Cli;
using Xunit;

namespace Groom.Tests.Cli;

public class EditorConfigGlobTests
{
    [Theory]
    [InlineData("*", "x/a.json", true)]
    [InlineData("*.json", "x/a.json", true)]
    [InlineData("/*.json", "x/a.json", false)]
    [InlineData("x/*.json", "x/a.json", true)]
    [InlineData("x/*.json", "y/x/a.json", false)]
    [InlineData("x/*.json", "x/y/a.json", false)]
    [InlineData("x/**.json", "x/y/a.json", true)]
    [InlineData("x/**/a.json", "x/a.json", true)]
    [InlineData("**/a.json", "a.json", true)]
    [InlineData("?.json", "ab.json", false)]
    [InlineData("[ab].json", "b.json", true)]
    [InlineData("[!ab].json", "b.json", false)]
    [InlineData("*.{json,yml}", "a.yml", true)]
    [InlineData("{a,{b,c}d}", "cd", true)]
    [InlineData("{a}", "{a}", true)]
    [InlineData("{a", "{a", true)]
    [InlineData("v{1..12}", "v7", true)]
    [InlineData("v{1..12}", "v13", false)]
    [InlineData("\\*", "*", true)]
    [InlineData("\\*", "a", false)]
    [InlineData("[z-a]", "z", false)]
    public void PatternsFollowTheSpecification(string pattern, string path, bool matches) =>
        Assert.Equal(matches, new EditorConfigGlob(pattern).IsMatch(path));
}
