using System;
using System.IO;
using System.Linq;
using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using Groom.Core;

namespace Groom.Cli;

internal static class CliApp
{
    public static int Run(string[] args, CliContext context)
    {
        var paths = new Argument<string[]>("paths") { Description = "Files, directories or globs." };
        var check = new Option<bool>("--check") { Description = "List files that would change; write nothing." };
        var fix = new Option<bool>("--fix") { Description = "Rewrite files in place." };
        var format = new Option<string>("--format") { Description = "Language to use. Required for stdin." };
        format.AcceptOnlyFromAmong([.. FileFormat.All.Select(known => known.Name.ToLowerInvariant())]);
        var noEditorConfig = new Option<bool>("--no-editorconfig")
        {
            Description = "Use Groom's defaults; read no .editorconfig.",
        };
        var noGitIgnore = new Option<bool>("--no-gitignore")
        {
            Description = "Read no .gitignore; .groomignore still applies.",
        };
        var force = new Option<bool>("--force")
        {
            Description = "Format named files even when .groomignore excludes them.",
        };
        var verbose = new Option<bool>("--verbose") { Description = "With --check or --fix, report each file." };
        var showUnknown = new Option<bool>("--show-unknown") { Description = "With --verbose, report unsupported files too." };

        // System.CommandLine takes a mistyped option for a path, and the rest of the command would still run.
        // By convention everything after -- is a path, whatever it looks like.
        var separator = Array.IndexOf(args, "--");
        var literal = separator < 0 ? 0 : args.Length - separator - 1;
        paths.Validators.Add(result =>
        {
            foreach (var token in result.Tokens.SkipLast(literal))
            {
                if (token.Value.StartsWith('-'))
                {
                    result.AddError($"Unknown option '{token.Value}'.");
                }
            }
        });

        var root = new RootCommand("Without --check or --fix, a single file is printed to stdout.")
        {
            paths, check, fix, format, noEditorConfig, noGitIgnore, force, verbose, showUnknown,
        };
        var init = new Command("init", "Write an .editorconfig with Groom's defaults in the current folder.");
        init.SetAction(_ => args.Length == 1
            ? Init.Run(context)
            : UsageError(context, "init takes no options or paths."));
        root.Add(init);

        var helpOption = root.Options.OfType<HelpOption>().Single();
        helpOption.Action = new TitledHelp((HelpAction)helpOption.Action!);
        root.SetAction(result => Execute(
            new Request(
                result.GetValue(paths) ?? [],
                result.GetValue(check),
                result.GetValue(fix),
                ToFileFormat(result.GetValue(format)),
                result.GetValue(verbose),
                result.GetValue(showUnknown),
                result.GetValue(noEditorConfig),
                result.GetValue(noGitIgnore),
                result.GetValue(force)),
            context));

        var bare = args.Length == 0;
        var parsed = root.Parse(bare ? ["--help"] : args);
        using var help = new StringWriter();
        var exitCode = parsed.Invoke(new InvocationConfiguration { Output = help, Error = context.Error });
        if (help.GetStringBuilder().Length > 0)
        {
            context.WriteLine(help.ToString().TrimEnd());
        }

        // System.CommandLine reports usage errors as 1, which here means "would change".
        // A bare call gets the help, but still fails: a script that lost its arguments must not pass.
        return bare || parsed.Errors.Count > 0 ? ExitCode.Error : exitCode;
    }

    private static FileFormat? ToFileFormat(string? name) =>
        FileFormat.All.FirstOrDefault(format => string.Equals(format.Name, name, StringComparison.OrdinalIgnoreCase));

    private static int Execute(Request request, CliContext context)
    {
        if (request is { Check: true, Fix: true })
        {
            return UsageError(context, "--check and --fix cannot be combined.");
        }

        if (request is { Verbose: true, Check: false, Fix: false })
        {
            return UsageError(context, "--verbose needs --check or --fix.");
        }

        if (request is { ShowUnknown: true, Verbose: false })
        {
            return UsageError(context, "--show-unknown needs --verbose.");
        }

        // Overriding exclusions for whatever a folder or pattern turns up could reach far too much.
        if (request.Force
            && (request.Paths.Length == 0 || request.Paths.Any(path => !IsSingleFile(path, context))))
        {
            return UsageError(context, "--force needs named files, not directories, globs or stdin.");
        }

        if (request.Paths.Length == 0)
        {
            return FormatStdin(request, context);
        }

        var writes = request.Check || request.Fix;
        if (!writes && (request.Paths.Length > 1 || !IsSingleFile(request.Paths[0], context)))
        {
            return UsageError(context, "Use --check or --fix for directories, globs or several files.");
        }

        if (request.Format is not null && request.Paths.Any(path => !IsSingleFile(path, context)))
        {
            return UsageError(context, "--format cannot be used with directories or globs.");
        }

        var collected = FileCollector.Collect(
            request.Paths, request.Format, !request.NoGitIgnore, request.Force, context);
        var failed = collected.Failed;
        var changed = false;

        var optionsFor = OptionsSource(request, context);

        void Report(string name, string status, string? reason = null)
        {
            if (request.Verbose)
            {
                context.WriteLine(reason is null ? $"{name} [{status}]" : $"{name} [{status}] ({reason})");
            }
        }

        foreach (var file in collected.Files)
        {
            if (file.IsIncidental && !request.ShowUnknown)
            {
                continue;
            }

            if (file.ExcludedBy is not null)
            {
                Report(file.DisplayPath, "EXCLUDED", file.ExcludedBy);

                // Without a word a skipped file would look as if it had passed.
                if (file.IsNamed && !request.Verbose)
                {
                    context.Error.WriteLine(
                        $"{file.DisplayPath}: skipped, excluded by {file.ExcludedBy}. Use --force to format it.");
                }

                continue;
            }

            if (file.Format is null)
            {
                Report(file.DisplayPath, "UNKNOWN");
                continue;
            }

            try
            {
                var source = SourceFile.Read(File.ReadAllBytes(file.FullPath));
                var options = optionsFor(file.FullPath, file.Format);
                if (!TryFormat(source.Text, file.Format, options, file.DisplayPath, context, out var formatted))
                {
                    failed = true;
                    Report(file.DisplayPath, "INVALID");
                    continue;
                }

                if (!writes)
                {
                    context.Output.Write(source.Encode(formatted));
                    continue;
                }

                if (formatted == source.Text)
                {
                    Report(file.DisplayPath, "OK");
                    continue;
                }

                if (request.Fix)
                {
                    SourceFile.Write(file.FullPath, source.Encode(formatted));
                }

                changed = true;
                if (request.Verbose)
                {
                    Report(file.DisplayPath, request.Fix ? "FIXED" : "CHANGE");
                }
                else
                {
                    context.WriteLine(file.DisplayPath);
                }
            }
            catch (Exception exception)
            {
                context.Error.WriteLine($"{file.DisplayPath}: {exception.Message}");
                failed = true;
                Report(file.DisplayPath, "INVALID");
            }
        }

        return failed ? ExitCode.Error
            : changed && request.Check ? ExitCode.WouldChange
            : ExitCode.Success;
    }

    private static int FormatStdin(Request request, CliContext context)
    {
        const string name = "<stdin>";

        if (request.Format is null)
        {
            return UsageError(context, "Give a path, or --format to read stdin.");
        }

        if (request.Fix)
        {
            return UsageError(context, "--fix needs a path.");
        }

        try
        {
            using var buffer = new MemoryStream();
            context.Input.CopyTo(buffer);
            var source = SourceFile.Read(buffer.ToArray());

            // Stdin takes the settings a file of this language would get in the working directory.
            var options = OptionsSource(request, context)(
                Path.Combine(context.WorkingDirectory, $"stdin{request.Format.Extensions[0]}"),
                request.Format);
            if (!TryFormat(source.Text, request.Format, options, name, context, out var formatted))
            {
                if (request.Verbose)
                {
                    context.WriteLine($"{name} [INVALID]");
                }

                return ExitCode.Error;
            }

            if (!request.Check)
            {
                context.Output.Write(source.Encode(formatted));
                return ExitCode.Success;
            }

            if (formatted == source.Text)
            {
                if (request.Verbose)
                {
                    context.WriteLine($"{name} [OK]");
                }

                return ExitCode.Success;
            }

            context.WriteLine(request.Verbose ? $"{name} [CHANGE]" : name);
            return ExitCode.WouldChange;
        }
        catch (Exception exception)
        {
            context.Error.WriteLine($"{name}: {exception.Message}");
            return ExitCode.Error;
        }
    }

    private static Func<string, FileFormat, FormatOptions> OptionsSource(Request request, CliContext context)
    {
        if (request.NoEditorConfig)
        {
            return (_, format) => format.DefaultOptions;
        }

        var config = new EditorConfig(context.Error.WriteLine);
        return (path, format) => config.OptionsFor(path, format.DefaultOptions);
    }

    private static bool TryFormat(
        string source, FileFormat format, FormatOptions options, string name, CliContext context, out string formatted)
    {
        try
        {
            formatted = format.Format(source, options);
            return true;
        }
        catch (PositionedException exception)
        {
            var (line, column) = TextPosition.Of(source, exception.Offset);
            context.Error.WriteLine($"{name}:{line}:{column}: {exception.Message}");
            formatted = "";
            return false;
        }
    }

    // A path that does not exist counts as a file, so that it is reported as missing.
    private static bool IsSingleFile(string path, CliContext context) =>
        !FileCollector.IsGlob(path) && !Directory.Exists(Path.GetFullPath(path, context.WorkingDirectory));

    private static int UsageError(CliContext context, string message)
    {
        context.Error.WriteLine(message);
        return ExitCode.Error;
    }

    private sealed class TitledHelp(HelpAction help) : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            var output = parseResult.InvocationConfiguration.Output;
            output.WriteLine("Groom, an opinionated source formatter.");
            output.WriteLine();
            return help.Invoke(parseResult);
        }
    }

    private sealed record Request(
        string[] Paths, bool Check, bool Fix, FileFormat? Format, bool Verbose, bool ShowUnknown, bool NoEditorConfig,
        bool NoGitIgnore, bool Force);
}
