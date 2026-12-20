using System;
using System.IO;

namespace Groom.Cli;

// The ignore files that apply inside one folder: its own and those of its parents.
internal sealed class IgnoreScope
{
    private readonly IgnoreScope? _parent;
    private readonly string _folder;
    private readonly IgnoreFile _groomIgnore;
    private readonly IgnoreFile _gitIgnore;

    private IgnoreScope(IgnoreScope? parent, string folder)
    {
        _parent = parent;
        _folder = folder;
        _groomIgnore = IgnoreFile.Load(Path.Combine(folder, ".groomignore"));
        _gitIgnore = IgnoreFile.Load(Path.Combine(folder, ".gitignore"));
    }

    // Null when the folder is itself excluded.
    public static IgnoreScope? For(string folder, string workingDirectory)
    {
        folder = Path.TrimEndingDirectorySeparator(folder);
        var top = FindTop(folder, Path.TrimEndingDirectorySeparator(workingDirectory));
        var scope = new IgnoreScope(null, top);
        if (top == folder)
        {
            return scope;
        }

        var current = top;
        foreach (var name in Path.GetRelativePath(top, folder).Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, name);
            if (scope.IsExcluded(current, isDirectory: true))
            {
                return null;
            }

            scope = scope.Enter(current);
        }

        return scope;
    }

    public IgnoreScope Enter(string folder) => new(this, folder);

    // Any .groomignore outranks every .gitignore, so that it can bring files back.
    public bool IsExcluded(string path, bool isDirectory) =>
        Match(path, isDirectory, scope => scope._groomIgnore)
        ?? Match(path, isDirectory, scope => scope._gitIgnore)
        ?? false;

    private bool? Match(string path, bool isDirectory, Func<IgnoreScope, IgnoreFile> select)
    {
        for (var scope = this; scope is not null; scope = scope._parent)
        {
            var relative = Path.GetRelativePath(scope._folder, path).Replace(Path.DirectorySeparatorChar, '/');
            if (select(scope).Match(relative, isDirectory) is { } excluded)
            {
                return excluded;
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
