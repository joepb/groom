using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Extensions.FileSystemGlobbing;
using Groom.Core;

namespace Groom.Cli;

// A file to work on has a format and no reason for exclusion. The others are only reported.
internal sealed record InputFile(string FullPath, string DisplayPath, Formatter? Format, string? ExcludedBy = null)
{
    // An unsupported file that was only come across, which is reported on request.
    public bool IsIncidental { get; init; }

    // Given by name on the command line, rather than found.
    public bool IsNamed { get; init; }

    public bool IsSupported => Format is not null && ExcludedBy is null;
}

internal static class FileCollector
{
    // FileSystemGlobbing knows no other wildcards.
    public static bool IsGlob(string path) => path.Contains('*');

    public static (IReadOnlyList<InputFile> Files, bool Failed) Collect(
        IEnumerable<string> paths, Formatter? format, bool useGitIgnore, bool force, CliContext context)
    {
        var files = new Dictionary<string, InputFile>(StringComparer.Ordinal);
        var failed = false;

        void Fail(string message)
        {
            context.Error.WriteLine(message);
            failed = true;
        }

        // A file that one argument leaves out may still be picked up by another.
        void Add(InputFile file)
        {
            if (!files.TryGetValue(file.FullPath, out var known)
                || (file.IsSupported && !known.IsSupported)
                || (known.IsIncidental && !file.IsIncidental)
                || (file.IsNamed && !known.IsSupported))
            {
                files[file.FullPath] = file;
            }
        }

        string Relative(string fullPath) => Path.GetRelativePath(context.WorkingDirectory, fullPath);

        foreach (var path in paths)
        {
            if (IsGlob(path) || Directory.Exists(Path.GetFullPath(path, context.WorkingDirectory)))
            {
                var found = false;
                var excluded = false;
                foreach (var (fullPath, exclusion) in Expand(path, context.WorkingDirectory, useGitIgnore, Fail))
                {
                    var detected = Formats.FromFilename(fullPath);
                    if (exclusion is null)
                    {
                        Add(new InputFile(fullPath, Relative(fullPath), detected) { IsIncidental = detected is null });
                        found |= detected is not null;
                        continue;
                    }

                    excluded = true;
                    var display = Relative(exclusion.Path) + (exclusion.IsDirectory ? "/" : "");
                    var reason = $"{Relative(exclusion.IgnoreFile)}: {exclusion.Line}";
                    var incidental = detected is null && !exclusion.IsDirectory;
                    Add(new InputFile(exclusion.Path, display, detected, reason) { IsIncidental = incidental });
                }

                if (!found)
                {
                    var hint = excluded ? " Ignore files exclude some or all of it." : "";
                    Fail($"{path}: no supported files found.{hint}");
                }
            }
            else
            {
                var fullPath = Path.GetFullPath(path, context.WorkingDirectory);
                if (!File.Exists(fullPath))
                {
                    Fail($"{path}: file not found.");
                    continue;
                }

                var chosen = format ?? Formats.FromFilename(fullPath);
                Exclusion? exclusion = null;
                if (!force)
                {
                    try
                    {
                        exclusion = ExclusionOfNamed(fullPath, context.WorkingDirectory);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        Fail($"{path}: {exception.Message}");
                        continue;
                    }
                }

                if (exclusion is not null)
                {
                    var reason = $"{Relative(exclusion.IgnoreFile)}: {exclusion.Line}";
                    Add(new InputFile(fullPath, path, chosen, reason) { IsNamed = true });
                    continue;
                }

                if (chosen is null)
                {
                    Fail($"{path}: unsupported file type. Use --format to name the language.");
                }

                Add(new InputFile(fullPath, path, chosen) { IsNamed = true });
            }
        }

        return (files.Values.OrderBy(file => file.DisplayPath, StringComparer.Ordinal).ToList(), failed);
    }

    // A named file is only left out by .groomignore: .gitignore is about what Git tracks.
    private static Exclusion? ExclusionOfNamed(string path, string workingDirectory)
    {
        var folder = Path.GetDirectoryName(path)!;
        var (scope, exclusion) = IgnoreScope.For(folder, workingDirectory, useGitIgnore: false);
        return exclusion ?? scope!.Excluding(path, isDirectory: false);
    }

    private static IEnumerable<(string Path, Exclusion? Exclusion)> Expand(
        string path, string workingDirectory, bool useGitIgnore, Action<string> fail)
    {
        if (!IsGlob(path))
        {
            return Walk(Path.GetFullPath(path, workingDirectory), workingDirectory, useGitIgnore, fail);
        }

        // Walk from the last folder before the first wildcard, and match the rest against what is found.
        var split = path.LastIndexOfAny(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], path.IndexOf('*')) + 1;
        var folder = Path.GetFullPath(split == 0 ? "." : path[..split], workingDirectory);
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var matcher = new Matcher(StringComparison.Ordinal);
        matcher.AddInclude(path[split..]);
        var entries = Walk(folder, workingDirectory, useGitIgnore, fail).ToList();
        var matched = matcher
            .Match(folder, entries.Where(entry => entry.Exclusion?.IsDirectory != true).Select(entry => entry.Path))
            .Files.Select(match => Path.GetFullPath(match.Path, folder))
            .ToHashSet(StringComparer.Ordinal);

        // An excluded folder is kept, because it may hide matches.
        return entries.Where(entry => entry.Exclusion?.IsDirectory == true || matched.Contains(entry.Path));
    }

    // Every file below the root, and what ignore files exclude. An excluded folder is not entered.
    private static IEnumerable<(string Path, Exclusion? Exclusion)> Walk(
        string root, string workingDirectory, bool useGitIgnore, Action<string> fail)
    {
        var pending = new Stack<(DirectoryInfo Folder, IgnoreScope Scope)>();
        var found = new List<(string, Exclusion?)>();

        try
        {
            var (scope, exclusion) = IgnoreScope.For(root, workingDirectory, useGitIgnore);
            if (scope is not null)
            {
                pending.Push((new DirectoryInfo(root), scope));
            }
            else
            {
                found.Add((exclusion!.Path, exclusion));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            fail($"{root}: {exception.Message}");
        }

        while (pending.TryPop(out var current))
        {
            try
            {
                foreach (var entry in current.Folder.GetFileSystemInfos())
                {
                    var isDirectory = entry is DirectoryInfo;
                    if (entry.LinkTarget is not null || (isDirectory && entry.Name == ".git"))
                    {
                        continue;
                    }

                    if (current.Scope.Excluding(entry.FullName, isDirectory) is { } exclusion)
                    {
                        found.Add((entry.FullName, exclusion));
                    }
                    else if (entry is DirectoryInfo child)
                    {
                        pending.Push((child, current.Scope.Enter(child.FullName)));
                    }
                    else
                    {
                        found.Add((entry.FullName, null));
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                fail($"{current.Folder.FullName}: {exception.Message}");
            }
        }

        return found;
    }
}
