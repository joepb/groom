using System;
using System.IO;
using System.Text;
using Groom.Cli;
using Xunit;

namespace Groom.Tests.Cli;

public sealed class CliAppTests : IDisposable
{
    private const string Ugly = "{\"a\":1}";
    private const string Pretty = "{\n  \"a\": 1\n}\n";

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

    [Theory]
    [InlineData(".")]
    [InlineData("**/*.json")]
    public void GitIgnoreCanBeTurnedOff(string path)
    {
        Add(".gitignore", "out/\na.json\n");
        Add(".groomignore", "b.json\n");
        Add("a.json", Ugly);
        Add("b.json", Ugly);
        Add("out/c.json", Ugly);

        Assert.Equal((1, "a.json\nout/c.json\n", ""), Run(["--no-gitignore", "--check", path]));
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

    [Theory]
    [InlineData("a.json")]
    [InlineData("out/b.json")]
    public void ANamedFileThatGroomIgnoreExcludesIsSkipped(string path)
    {
        Add(".groomignore", "a.json\nout/\n");
        Add(path, Ugly);

        var (exitCode, output, error) = Run(["--fix", path]);

        Assert.Equal((0, ""), (exitCode, output));
        Assert.StartsWith($"{path}: skipped, excluded by .groomignore: ", error);
        Assert.Equal(Ugly, Content(path));
    }

    [Fact]
    public void ASkippedFileIsNotPrinted()
    {
        Add(".groomignore", "a.json\n");
        Add("a.json", Ugly);

        var (exitCode, output, error) = Run(["a.json"]);

        Assert.Equal((0, ""), (exitCode, output));
        Assert.Contains("--force", error);
    }

    [Fact]
    public void VerboseReportsASkippedFileWithoutTheNote()
    {
        Add(".groomignore", "*.json\n");
        Add("a.json", Ugly);
        Add("b.json", Ugly);

        Assert.Equal(
            (0, "a.json [EXCLUDED] (.groomignore: *.json)\nb.json [EXCLUDED] (.groomignore: *.json)\n", ""),
            Run(["--check", "--verbose", "a.json", "b.json"]));
    }

    [Fact]
    public void ForceFormatsNamedFilesThatAreExcluded()
    {
        Add(".groomignore", "*.json\n");
        Add("a.json", Ugly);
        Add("b.json", Ugly);

        Assert.Equal((0, "a.json\nb.json\n", ""), Run(["--fix", "--force", "a.json", "b.json"]));
        Assert.Equal(Pretty, Content("a.json"));
        Assert.Equal(Pretty, Content("b.json"));
    }

    [Fact]
    public void ASkippedNamedFileIsStillMentionedNextToADirectory()
    {
        Add(".groomignore", "a.json\n");
        Add("a.json", Ugly);
        Add("b.json", Pretty);

        var (exitCode, _, error) = Run(["--check", ".", "a.json"]);

        Assert.Equal(0, exitCode);
        Assert.StartsWith("a.json: skipped", error);
    }

    [Fact]
    public void GitIgnoreDoesNotSkipANamedFile()
    {
        Add(".gitignore", "a.json\n");
        Add("a.json", Ugly);

        Assert.Equal(0, Run(["--fix", "a.json"]).ExitCode);
        Assert.Equal(Pretty, Content("a.json"));
    }

    [Fact]
    public void VerboseReportsEveryFileInADirectory()
    {
        Add(".gitignore", "out/\n*.g.json\n");
        Add("a.json", Ugly);
        Add("b.json", Pretty);
        Add("c.json", "{");
        Add("d.g.json", Ugly);
        Add("notes.txt", "");
        Add("out/deep/e.json", Ugly);

        var (exitCode, output, error) = Run(["--check", "--verbose", "--show-unknown", "."]);

        Assert.Equal(2, exitCode);
        Assert.Equal(
            ".gitignore [UNKNOWN]\n"
            + "a.json [CHANGE]\n"
            + "b.json [OK]\n"
            + "c.json [INVALID]\n"
            + "d.g.json [EXCLUDED] (.gitignore: *.g.json)\n"
            + "notes.txt [UNKNOWN]\n"
            + "out/ [EXCLUDED] (.gitignore: out/)\n",
            output);
        Assert.StartsWith("c.json:1:", error);
    }

    [Fact]
    public void VerboseLeavesOutUnsupportedFilesItOnlyCameAcross()
    {
        Add(".gitignore", "out/\n*.tmp\n*.g.json\n");
        Add("a.json", Pretty);
        Add("b.g.json", Ugly);
        Add("c.tmp", "");
        Add("notes.txt", "");
        Add("out/d.json", Ugly);

        Assert.Equal(
            "a.json [OK]\nb.g.json [EXCLUDED] (.gitignore: *.g.json)\nout/ [EXCLUDED] (.gitignore: out/)\n",
            Run(["--check", "--verbose", "."]).Output);
    }

    [Fact]
    public void VerboseAlwaysReportsAnUnsupportedFileThatWasNamed()
    {
        Add("notes.txt", "");

        var (exitCode, output, _) = Run(["--check", "--verbose", ".", "notes.txt"]);

        Assert.Equal(2, exitCode);
        Assert.Equal("notes.txt [UNKNOWN]\n", output);
    }

    [Fact]
    public void VerboseFixReportsWhatWasRewritten()
    {
        Add("a.json", Ugly);
        Add("b.json", Pretty);
        Add("notes.txt", "");

        Assert.Equal((0, "a.json [FIXED]\nb.json [OK]\nnotes.txt [UNKNOWN]\n", ""), Run(["--fix", "--verbose", "--show-unknown", "."]));
    }

    [Fact]
    public void VerboseGlobReportsOnlyItsMatchesAndExcludedFolders()
    {
        Add(".groomignore", "out/\n*.tmp\n");
        Add("a.json", Pretty);
        Add("b.tmp", "");
        Add("notes.txt", "");
        Add("out/c.json", Ugly);

        Assert.Equal(
            "a.json [OK]\nout/ [EXCLUDED] (.groomignore: out/)\n",
            Run(["--check", "--verbose", "**/*.json"]).Output);
    }

    [Fact]
    public void VerboseNamesTheExcludedFolderAboveTheArgument()
    {
        Add(".gitignore", "out/\n");
        Add("out/deep/a.json", Ugly);

        Assert.Equal("out/ [EXCLUDED] (.gitignore: out/)\n", Run(["--check", "--verbose", "out/deep"]).Output);
    }

    [Fact]
    public void AFileNamedAsWellAsExcludedIsWorkedOnOnce()
    {
        Add(".gitignore", "a.json\n");
        Add("a.json", Ugly);
        Add("b.json", Pretty);

        Assert.Equal(
            ".gitignore [UNKNOWN]\na.json [CHANGE]\nb.json [OK]\n",
            Run(["--check", "--verbose", "--show-unknown", ".", "a.json"]).Output);
    }

    [Theory]
    [InlineData("{\"a\":1}", 1, "<stdin> [CHANGE]\n")]
    [InlineData("{\n  \"a\": 1\n}\n", 0, "<stdin> [OK]\n")]
    [InlineData("{", 2, "<stdin> [INVALID]\n")]
    public void VerboseReportsStdin(string input, int expectedExitCode, string expected)
    {
        var (exitCode, output, _) = Run(["--check", "--verbose", "--format", "json"], Encoding.UTF8.GetBytes(input));

        Assert.Equal(expectedExitCode, exitCode);
        Assert.Equal(expected, output);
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
    public void AFileWithWindowsLineEndingsPassesTheCheck()
    {
        Add("a.json", Pretty.Replace("\n", "\r\n"));

        Assert.Equal((0, "", ""), Run(["--check", "a.json"]));
    }

    private const string Source = "{\"a\":[1,2]}";

    [Fact]
    public void EditorConfigSetsTheOptions()
    {
        Add(".editorconfig", "root = true\n[*]\nindent_style = tab\nend_of_line = crlf\ninsert_final_newline = false\n");
        Add("a.json", Source);

        Assert.Equal("{\r\n\t\"a\": [1, 2]\r\n}", Run(["a.json"]).Output);
    }

    [Fact]
    public void MaxLineLengthIsFollowed()
    {
        Add(".editorconfig", "root = true\n[*]\nmax_line_length = 10\n");
        Add("a.json", Source);

        Assert.Equal("{\n  \"a\": [\n    1,\n    2\n  ]\n}\n", Run(["a.json"]).Output);
    }

    [Fact]
    public void CloserFilesAndLaterSectionsWinPerKey()
    {
        Add(".editorconfig", "root = true\n[*]\nindent_size = 8\nend_of_line = crlf\n");
        Add("sub/.editorconfig", "[*]\nindent_size = 3\n[*.{json,yml}]\nindent_size = 6\n[*.cs]\nindent_size = 1\n");
        Add("sub/a.json", Ugly);

        Assert.Equal("{\r\n      \"a\": 1\r\n}\r\n", Run(["sub/a.json"]).Output);
    }

    [Fact]
    public void NothingAboveARootFileCounts()
    {
        Add(".editorconfig", "[*]\nindent_size = 8\n");
        Add("sub/.editorconfig", "root = true\n");
        Add("sub/a.json", Ugly);

        Assert.Equal(Pretty, Run(["sub/a.json"]).Output);
    }

    [Theory]
    [InlineData("indent_style = tab\ntab_width = 8\nindent_size = 2", 8)]
    [InlineData("indent_size = tab\ntab_width = 3", 3)]
    [InlineData("indent_size = 2\ntab_width = 8", 2)]
    [InlineData("indent_size = 2\nindent_size = unset", 2)]
    public void IndentSizeAndTabWidthAreCombined(string settings, int width)
    {
        // The width of a level decides whether the array still fits.
        Add(".editorconfig", $"root = true\n[*]\nmax_line_length = {width + 11}\n{settings}\n");
        Add("fits.json", Source);
        Add("narrow/.editorconfig", $"[*]\nmax_line_length = {width + 10}\n");
        Add("narrow/breaks.json", Source);

        Assert.Contains("[1, 2]", Run(["fits.json"]).Output);
        Assert.DoesNotContain("[1, 2]", Run(["narrow/breaks.json"]).Output);
    }

    [Fact]
    public void AnUnusableValueIsWarnedAboutOnceAndTheDefaultUsed()
    {
        Add(".editorconfig", "root = true\n[*]\nindent_size = banana\n");
        Add("a.json", Ugly);
        Add("b.json", Pretty);

        var (exitCode, output, error) = Run(["--check", "."]);

        Assert.Equal(1, exitCode);
        Assert.Equal("a.json\n", output);
        Assert.Equal(
            $"{FullPath(".editorconfig")}:3: warning: unusable value 'banana' for indent_size; using the default.",
            error.TrimEnd());
    }

    [Fact]
    public void AWarningStaysOutOfPrintedContent()
    {
        Add(".editorconfig", "root = true\n[*]\nindent_size = banana\n");
        Add("a.json", Ugly);

        var (exitCode, output, error) = Run(["a.json"]);

        Assert.Equal(0, exitCode);
        Assert.Equal(Pretty, output);
        Assert.Contains("banana", error);
    }

    [Fact]
    public void StdinTakesTheSettingsOfTheWorkingDirectory()
    {
        Add(".editorconfig", "root = true\n[*.json]\nindent_size = 4\n");

        Assert.Equal("{\n    \"a\": 1\n}\n", Run(["--format", "json"], Encoding.UTF8.GetBytes(Ugly)).Output);
    }

    [Fact]
    public void EditorConfigIsNotReadWhenTurnedOff()
    {
        Add(".editorconfig", "root = true\n[*]\nindent_size = 4\ninsert_final_newline = banana\n");
        Add("a.json", Ugly);

        Assert.Equal((0, Pretty, ""), Run(["--no-editorconfig", "a.json"]));
        Assert.Equal((0, Pretty, ""), Run(["--no-editorconfig", "--format", "json"], Encoding.UTF8.GetBytes(Ugly)));
        Assert.Equal((1, "a.json\n", ""), Run(["--no-editorconfig", "--check", "a.json"]));
        Assert.Equal(0, Run(["--no-editorconfig", "--fix", "a.json"]).ExitCode);
        Assert.Equal(Pretty, Content("a.json"));
    }

    private const string Written =
        "[*.json]\nindent_style = space\nindent_size = 2\nmax_line_length = 120\n"
        + "insert_final_newline = true\ntrim_trailing_whitespace = true\n";

    [Fact]
    public void InitWritesTheDefaults()
    {
        Assert.Equal((0, "Wrote .editorconfig\n", ""), Run(["init"]));
        Assert.Equal("# Written by groom init with Groom's defaults.\nroot = true\n\n" + Written, Content(".editorconfig"));
    }

    [Fact]
    public void InitBelowAnotherEditorConfigIsNotARoot()
    {
        Add(".editorconfig", "root = true\n");
        Directory.CreateDirectory(FullPath("sub"));

        Assert.Equal(0, Run(["init"], from: "sub").ExitCode);
        Assert.Equal("# Written by groom init with Groom's defaults.\n\n" + Written, Content("sub/.editorconfig"));
    }

    [Fact]
    public void InitNeverOverwrites()
    {
        Add(".editorconfig", "mine");

        var (exitCode, output, error) = Run(["init"]);

        Assert.Equal((2, ""), (exitCode, output));
        Assert.Contains("already exists", error);
        Assert.Equal("mine", Content(".editorconfig"));
    }

    [Theory]
    [InlineData("init", "--fix")]
    [InlineData("--fix", "init")]
    [InlineData("init", "a.json")]
    public void InitTakesNothingElse(params string[] args)
    {
        Assert.Equal(2, Run(args).ExitCode);
        Assert.False(File.Exists(FullPath(".editorconfig")));
    }

    [Fact]
    public void AFileNamedInitCanStillBeFormatted()
    {
        Add("init", Ugly);

        Assert.Equal(Pretty, Run(["--format", "json", "./init"]).Output);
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
    [InlineData("--check", "--force", ".")]
    [InlineData("--check", "--force", "*.json")]
    [InlineData("--check", "--force", "a.json", ".")]
    [InlineData("--force", "--format", "json")]
    [InlineData("--verbose", "a.json")]
    [InlineData("--check", "--show-unknown", "a.json")]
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
