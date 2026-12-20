using System;
using System.IO;
using System.Linq;
using System.Text;
using Groom.Core;

namespace Groom.Cli;

internal static class Init
{
    private const string FileName = ".editorconfig";

    public static int Run(CliContext context)
    {
        var path = Path.Combine(context.WorkingDirectory, FileName);
        var content = Encoding.UTF8.GetBytes(Content(isRoot: !HasParentConfig(context.WorkingDirectory)));

        try
        {
            // CreateNew fails when anything is there already, so nothing can be overwritten.
            using var stream = new FileStream(path, FileMode.CreateNew);
            stream.Write(content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            context.Error.WriteLine(File.Exists(path)
                ? $"{FileName} already exists; nothing was changed."
                : $"{FileName}: {exception.Message}");
            return ExitCode.Error;
        }

        context.WriteLine($"Wrote {FileName}");
        return ExitCode.Success;
    }

    // A new root file would cut off the settings of the folders above.
    private static bool HasParentConfig(string folder)
    {
        for (var parent = Path.GetDirectoryName(folder); parent is not null; parent = Path.GetDirectoryName(parent))
        {
            if (File.Exists(Path.Combine(parent, FileName)))
            {
                return true;
            }
        }

        return false;
    }

    private static string Content(bool isRoot)
    {
        var content = new StringBuilder("# Written by groom init with Groom's defaults.\n");
        if (isRoot)
        {
            content.Append("root = true\n");
        }

        foreach (var format in FileFormat.All)
        {
            AppendSection(content, format);
        }

        return content.ToString();
    }

    private static void AppendSection(StringBuilder content, FileFormat format)
    {
        var extensions = format.Extensions.Select(extension => extension.TrimStart('.')).ToList();
        var pattern = extensions.Count == 1 ? extensions[0] : "{" + string.Join(",", extensions) + "}";
        var options = format.DefaultOptions;

        void Set(string key, string value) => content.Append($"{key} = {value}\n");

        content.Append($"\n[*.{pattern}]\n");
        Set("indent_style", options.IndentStyle == IndentStyle.Tab ? "tab" : "space");
        Set("indent_size", $"{options.IndentSize}");
        Set("max_line_length", $"{options.MaxLineLength}");

        // EditorConfig has no word for Auto; leaving the key out means the same.
        if (options.EndOfLine != EndOfLine.Auto)
        {
            Set("end_of_line", options.EndOfLine.ToString().ToLowerInvariant());
        }

        Set("insert_final_newline", options.InsertFinalNewline ? "true" : "false");
        Set("trim_trailing_whitespace", options.TrimTrailingWhitespace ? "true" : "false");
    }
}
