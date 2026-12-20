using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Extensions.FileSystemGlobbing;

namespace Groom.Cli;

internal sealed record InputFile(string FullPath, string DisplayPath, FileFormat Format);

internal static class FileCollector
{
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
                var excluded = false;
                foreach (var fullPath in Expand(path, context.WorkingDirectory, Fail, () => excluded = true))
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
                    var reason = excluded ? " Ignore files exclude some or all of it." : "";
                    Fail($"{path}: no supported files found.{reason}");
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

    private static IEnumerable<string> Expand(
        string path, string workingDirectory, Action<string> fail, Action excluded)
    {
        if (!IsGlob(path))
        {
            return Walk(Path.GetFullPath(path, workingDirectory), workingDirectory, fail, excluded);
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
        return matcher.Match(folder, Walk(folder, workingDirectory, fail, excluded))
            .Files.Select(match => Path.GetFullPath(match.Path, folder));
    }

    // Every file below the root that no ignore file excludes. An excluded folder is not entered.
    private static IEnumerable<string> Walk(string root, string workingDirectory, Action<string> fail, Action excluded)
    {
        var pending = new Stack<(DirectoryInfo Folder, IgnoreScope Scope)>();

        try
        {
            if (IgnoreScope.For(root, workingDirectory) is { } rootScope)
            {
                pending.Push((new DirectoryInfo(root), rootScope));
            }
            else
            {
                excluded();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            fail($"{root}: {exception.Message}");
        }

        while (pending.TryPop(out var current))
        {
            var files = new List<string>();
            try
            {
                foreach (var entry in current.Folder.GetFileSystemInfos())
                {
                    var isDirectory = entry is DirectoryInfo;
                    if (entry.LinkTarget is not null || (isDirectory && entry.Name == ".git"))
                    {
                        continue;
                    }

                    if (current.Scope.IsExcluded(entry.FullName, isDirectory))
                    {
                        excluded();
                    }
                    else if (entry is DirectoryInfo child)
                    {
                        pending.Push((child, current.Scope.Enter(child.FullName)));
                    }
                    else
                    {
                        files.Add(entry.FullName);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                fail($"{current.Folder.FullName}: {exception.Message}");
            }

            foreach (var file in files)
            {
                yield return file;
            }
        }
    }
}
