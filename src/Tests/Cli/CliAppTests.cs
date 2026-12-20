using System;
using System.IO;
using System.Text;
using Groom.Cli;
using Xunit;

namespace Groom.Tests.Cli;

public sealed class CliAppTests : IDisposable
{
    private const string Ugly = "{\"a\":1}";
    private const string Pretty = "{\n    \"a\": 1\n}\n";

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("groom-tests-");

    public void Dispose() => _folder.Delete(recursive: true);

    private string FullPath(string name) => Path.Combine(_folder.FullName, name);

    private void Add(string name, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FullPath(name))!);
        File.WriteAllBytes(FullPath(name), Encoding.UTF8.GetBytes(content));
    }

    private string Content(string name) => Encoding.UTF8.GetString(File.ReadAllBytes(FullPath(name)));

    private (int ExitCode, string Output, string Error) Run(string[] args, byte[]? input = null, string from = "")
    {
        using var stdin = new MemoryStream(input ?? []);
        using var stdout = new MemoryStream();
        using var stderr = new StringWriter();
        var exitCode = CliApp.Run(args, new CliContext(stdin, stdout, stderr, FullPath(from)));
        return (exitCode, Encoding.UTF8.GetString(stdout.ToArray()), stderr.ToString());
    }

    [Fact]
    public void SingleFileIsPrintedAndLeftAlone()
    {
        Add("a.json", Ugly);

        var (exitCode, output, _) = Run(["a.json"]);

        Assert.Equal(0, exitCode);
        Assert.Equal(Pretty, output);
        Assert.Equal(Ugly, Content("a.json"));
    }

    [Fact]
    public void CheckListsChangedFilesAndWritesNothing()
    {
        Add("a.json", Ugly);
        Add("b.json", Pretty);

        var (exitCode, output, _) = Run(["--check", "."]);

        Assert.Equal(1, exitCode);
        Assert.Equal("a.json\n", output);
        Assert.Equal(Ugly, Content("a.json"));
    }

    [Fact]
    public void CheckSucceedsWhenNothingWouldChange()
    {
        Add("a.json", Pretty);

        Assert.Equal((0, "", ""), Run(["--check", "a.json"]));
    }

    [Fact]
    public void FixRewritesTheSupportedFilesOfADirectory()
    {
        Add("a.json", Ugly);
        Add("sub/b.json", Ugly);
        Add(".git/c.json", Ugly);
        Add("notes.txt", Ugly);

        var (exitCode, _, _) = Run(["--fix", "."]);

        Assert.Equal(0, exitCode);
        Assert.Equal(Pretty, Content("a.json"));
        Assert.Equal(Pretty, Content("sub/b.json"));
        Assert.Equal(Ugly, Content(".git/c.json"));
        Assert.Equal(Ugly, Content("notes.txt"));
        Assert.Empty(Directory.GetFiles(_folder.FullName, "*.tmp", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("*.json", true, false)]
    [InlineData("**/*.json", true, true)]
    [InlineData("sub/*.json", false, true)]
    public void GlobsSelectFiles(string glob, bool top, bool nested)
    {
        Add("a.json", Ugly);
        Add("sub/b.json", Ugly);

        Assert.Equal(0, Run(["--fix", glob]).ExitCode);
        Assert.Equal(top ? Pretty : Ugly, Content("a.json"));
        Assert.Equal(nested ? Pretty : Ugly, Content("sub/b.json"));
    }

    [Theory]
    [InlineData(".")]
    [InlineData("**/*.json")]
    public void IgnoreFilesExcludeFromDirectoriesAndGlobs(string path)
    {
        Add(".gitignore", "bin/\n*.g.json\n");
        Add("bin/a.json", Ugly);
        Add("sub/.gitignore", "c.json\n");
        Add("sub/b.g.json", Ugly);
        Add("sub/c.json", Ugly);
        Add("sub/d.json", Ugly);
        Add("c.json", Ugly);

        Assert.Equal((1, "c.json\nsub/d.json\n", ""), Run(["--check", path]));
    }

    [Fact]
    public void EveryFolderIsSearchedWithoutIgnoreFiles()
    {
        Add("bin/a.json", Ugly);
        Add("node_modules/b.json", Ugly);

        Assert.Equal((1, "bin/a.json\nnode_modules/b.json\n", ""), Run(["--check", "."]));
    }

    [Fact]
    public void GroomIgnoreOutranksGitIgnore()
    {
        Add(".gitignore", "kept/\n");
        Add("sub/.gitignore", "a.json\n");
        Add(".groomignore", "!kept/\n!a.json\nskipped.json\n");
        Add("kept/b.json", Ugly);
        Add("sub/a.json", Ugly);
        Add("skipped.json", Ugly);

        Assert.Equal((1, "kept/b.json\nsub/a.json\n", ""), Run(["--check", "."]));
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "sub")]
    public void IgnoreFilesAboveTheWorkingDirectoryCountInARepository(bool repository, string from)
    {
        if (repository)
        {
            Directory.CreateDirectory(FullPath(".git"));
            from = "sub";
        }

        Add(".gitignore", "a.json\n");
        Add("sub/a.json", Ugly);
        Add("sub/b.json", Ugly);

        var expected = repository ? "b.json\n" : "a.json\nb.json\n";
        Assert.Equal(expected, Run(["--check", "."], from: from).Output);
    }

    [Theory]
    [InlineData("out")]
    [InlineData("out/deep")]
    [InlineData("out/**/*.json")]
    public void AnExcludedFolderStaysExcludedWhenNamed(string path)
    {
        Add(".gitignore", "out/\n");
        Add("out/deep/a.json", Ugly);

        var (exitCode, _, error) = Run(["--fix", path]);

        Assert.Equal(2, exitCode);
        Assert.Contains("Ignore files exclude", error);
        Assert.Equal(Ugly, Content("out/deep/a.json"));
    }

    [Fact]
    public void ANamedFileIsProcessedEvenWhenExcluded()
    {
        Add(".gitignore", "a.json\n");
        Add("a.json", Ugly);

        Assert.Equal(0, Run(["--fix", "a.json"]).ExitCode);
        Assert.Equal(Pretty, Content("a.json"));
    }

    [Fact]
    public void BrokenFileIsReportedAndTheRestAreStillFixed()
    {
        Add("a.json", "{\n  \"a\": }");
        Add("b.json", Ugly);

        var (exitCode, _, error) = Run(["--fix", "."]);

        Assert.Equal(2, exitCode);
        Assert.StartsWith("a.json:2:8: ", error);
        Assert.Equal("{\n  \"a\": }", Content("a.json"));
        Assert.Equal(Pretty, Content("b.json"));
    }

    [Fact]
    public void ByteOrderMarkIsKept()
    {
        Add("a.json", "\uFEFF" + Ugly);

        Assert.Equal(0, Run(["--fix", "a.json"]).ExitCode);
        Assert.Equal([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Pretty)], File.ReadAllBytes(FullPath("a.json")));
    }

    [Fact]
    public void InvalidUtf8IsAnErrorAndTheFileIsUntouched()
    {
        byte[] bytes = [(byte)'"', 0xFF, (byte)'"'];
        File.WriteAllBytes(FullPath("a.json"), bytes);

        Assert.Equal(2, Run(["--fix", "a.json"]).ExitCode);
        Assert.Equal(bytes, File.ReadAllBytes(FullPath("a.json")));
    }

    [Fact]
    public void StdinIsFormattedWithTheNamedLanguage()
    {
        var (exitCode, output, _) = Run(["--format", "json"], Encoding.UTF8.GetBytes(Ugly));

        Assert.Equal(0, exitCode);
        Assert.Equal(Pretty, output);
    }

    [Fact]
    public void StdinCanBeChecked() =>
        Assert.Equal((1, "<stdin>\n", ""), Run(["--check", "--format", "json"], Encoding.UTF8.GetBytes(Ugly)));

    [Fact]
    public void FormatOverridesTheExtensionOfANamedFile()
    {
        Add("some.config", Ugly);

        Assert.Equal(Pretty, Run(["--format", "json", "some.config"]).Output);
    }

    [Theory]
    [InlineData("--check", "--fix", "a.json")]
    [InlineData(".")]
    [InlineData("*.json")]
    [InlineData("a.json", "a.json")]
    [InlineData("--fix", "--format", "json")]
    [InlineData("--fix", "--format", "json", ".")]
    [InlineData("--format", "yaml")]
    [InlineData("--unknown")]
    [InlineData("--fix", "--unknown", "a.json")]
    [InlineData("--check", "missing.json")]
    [InlineData("--check", "notes.txt")]
    [InlineData("--check", "*.yaml")]
    public void MisuseExitsWithAnError(params string[] args)
    {
        Add("a.json", Ugly);
        Add("notes.txt", Ugly);

        var (exitCode, _, error) = Run(args);

        Assert.Equal(2, exitCode);
        Assert.NotEmpty(error);
        Assert.Equal(Ugly, Content("a.json"));
    }

    [Theory]
    [InlineData("--fix", "--", "-a.json")]
    [InlineData("--fix", "--", "-*.json")]
    [InlineData("--fix", "./-a.json")]
    public void FilesThatLookLikeOptionsCanBeNamed(params string[] args)
    {
        Add("-a.json", Ugly);

        Assert.Equal(0, Run(args).ExitCode);
        Assert.Equal(Pretty, Content("-a.json"));
    }

    [Fact]
    public void ExistingFileThatLooksLikeAnOptionNeedsTheSeparator()
    {
        Add("-a.json", Ugly);

        Assert.Equal(2, Run(["--fix", "-a.json"]).ExitCode);
        Assert.Equal(Ugly, Content("-a.json"));
    }

    [Fact]
    public void HelpIsPrinted()
    {
        var (exitCode, output, _) = Run(["--help"]);

        Assert.Equal(0, exitCode);
        Assert.StartsWith("Groom, an opinionated source formatter.", output);
        Assert.Contains("--check", output);
    }

    [Fact]
    public void BareCallPrintsTheHelpAndFails()
    {
        var (exitCode, output, error) = Run([]);

        Assert.Equal(2, exitCode);
        Assert.Equal(Run(["--help"]).Output, output);
        Assert.Empty(error);
    }
}
