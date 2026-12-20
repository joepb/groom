using System;
using System.IO;

namespace Groom.Cli;

internal sealed record Exclusion(string Path, bool IsDirectory, string IgnoreFile, string Line);

// The ignore files that apply inside one folder: its own and those of its parents.
internal sealed class IgnoreScope
{
    private readonly IgnoreScope? _parent;
    private readonly string _folder;
    private readonly IgnoreFile _groomIgnore;
    private readonly IgnoreFile _gitIgnore;
    private readonly bool _useGitIgnore;

    private IgnoreScope(IgnoreScope? parent, string folder, bool useGitIgnore)
    {
        _useGitIgnore = useGitIgnore;
        _parent = parent;
        _folder = folder;
        _groomIgnore = IgnoreFile.Load(Path.Combine(folder, ".groomignore"));
        _gitIgnore = useGitIgnore ? IgnoreFile.Load(Path.Combine(folder, ".gitignore")) : IgnoreFile.Empty;
    }

    // No scope when the folder, or one above it, is itself excluded.
    public static (IgnoreScope? Scope, Exclusion? Exclusion) For(
        string folder, string workingDirectory, bool useGitIgnore)
    {
        folder = Path.TrimEndingDirectorySeparator(folder);
        var top = FindTop(folder, Path.TrimEndingDirectorySeparator(workingDirectory));
        var scope = new IgnoreScope(null, top, useGitIgnore);
        if (top == folder)
        {
            return (scope, null);
        }

        var current = top;
        foreach (var name in Path.GetRelativePath(top, folder).Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, name);
            if (scope.Excluding(current, isDirectory: true) is { } exclusion)
            {
                return (null, exclusion);
            }

            scope = scope.Enter(current);
        }

        return (scope, null);
    }

    public IgnoreScope Enter(string folder) => new(this, folder, _useGitIgnore);

    // Why the path is left out, or null when it is not.
    // Any .groomignore outranks every .gitignore, so that it can bring files back.
    public Exclusion? Excluding(string path, bool isDirectory)
    {
        var match = Match(path, isDirectory, ".groomignore", scope => scope._groomIgnore)
            ?? Match(path, isDirectory, ".gitignore", scope => scope._gitIgnore);
        return match is { Rule.Negated: false } found
            ? new Exclusion(path, isDirectory, found.File, found.Rule.Line)
            : null;
    }

    private (string File, IgnoreFile.Rule Rule)? Match(
        string path, bool isDirectory, string name, Func<IgnoreScope, IgnoreFile> select)
    {
        for (var scope = this; scope is not null; scope = scope._parent)
        {
            var relative = Path.GetRelativePath(scope._folder, path).Replace(Path.DirectorySeparatorChar, '/');
            if (select(scope).Match(relative, isDirectory) is { } rule)
            {
                return (Path.Combine(scope._folder, name), rule);
            }
        }

        return null;
    }

    // The repository root. Outside a repository, the working directory if the folder is inside it.
    private static string FindTop(string folder, string workingDirectory)
    {
        for (var current = folder; current is not null; current = Path.GetDirectoryName(current))
        {
            var git = Path.Combine(current, ".git");
            if (Directory.Exists(git) || File.Exists(git))
            {
                return current;
            }
        }

        var relative = Path.GetRelativePath(workingDirectory, folder);
        var inside = relative != ".."
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
        return inside ? workingDirectory : folder;
    }
}
