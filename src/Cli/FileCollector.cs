using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Extensions.FileSystemGlobbing;

namespace Groom.Cli;

internal sealed record InputFile(string FullPath, string DisplayPath, FileFormat Format);

internal static class FileCollector
{
    private static readonly string[] SkippedFolders = [".git", "bin", "obj", "node_modules"];

    // FileSystemGlobbing knows no other wildcards.
    public static bool IsGlob(string path) => path.Contains('*');

    public static (IReadOnlyList<InputFile> Files, bool Failed) Collect(
        IEnumerable<string> paths, FileFormat? format, CliContext context)
    {
        var files = new Dictionary<string, InputFile>(StringComparer.Ordinal);
        var failed = false;

        void Fail(string message)
        {
            context.Error.WriteLine(message);
            failed = true;
        }

        foreach (var path in paths)
        {
            if (IsGlob(path) || Directory.Exists(Path.GetFullPath(path, context.WorkingDirectory)))
            {
                var found = false;
                foreach (var fullPath in Expand(path, context.WorkingDirectory, Fail))
                {
                    if (FileFormat.FromFilename(fullPath) is not { } detected)
                    {
                        continue;
                    }

                    var display = Path.GetRelativePath(context.WorkingDirectory, fullPath);
                    files.TryAdd(fullPath, new InputFile(fullPath, display, detected));
                    found = true;
                }

                if (!found)
                {
                    Fail($"{path}: no supported files found.");
                }
            }
            else
            {
                var fullPath = Path.GetFullPath(path, context.WorkingDirectory);
                if (!File.Exists(fullPath))
                {
                    Fail($"{path}: file not found.");
                }
                else if ((format ?? FileFormat.FromFilename(fullPath)) is not { } chosen)
                {
                    Fail($"{path}: unsupported file type. Use --format to name the language.");
                }
                else
                {
                    files.TryAdd(fullPath, new InputFile(fullPath, path, chosen));
                }
            }
        }

        return (files.Values.OrderBy(file => file.DisplayPath, StringComparer.Ordinal).ToList(), failed);
    }

    private static IEnumerable<string> Expand(string path, string workingDirectory, Action<string> fail)
    {
        if (!IsGlob(path))
        {
            return Walk(Path.GetFullPath(path, workingDirectory), SkippedFolders, fail);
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
        // A glob means what it says, so no folder is left out.
        return matcher.Match(folder, Walk(folder, [], fail)).Files.Select(match => Path.GetFullPath(match.Path, folder));
    }

    private static IEnumerable<string> Walk(string root, string[] skipped, Action<string> fail)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));

        while (pending.TryPop(out var folder))
        {
            FileSystemInfo[] entries;
            try
            {
                entries = folder.GetFileSystemInfos();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                fail($"{folder.FullName}: {exception.Message}");
                continue;
            }

            foreach (var entry in entries)
            {
                if (entry.LinkTarget is not null)
                {
                    continue;
                }

                if (entry is not DirectoryInfo child)
                {
                    yield return entry.FullName;
                }
                else if (!skipped.Contains(child.Name))
                {
                    pending.Push(child);
                }
            }
        }
    }
}
