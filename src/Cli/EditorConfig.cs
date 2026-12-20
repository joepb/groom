using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Groom.Core;

namespace Groom.Cli;

// The options .editorconfig gives for a file. Files are read once per run.
internal sealed class EditorConfig(Action<string> warn)
{
    private readonly Dictionary<string, ConfigFile?> _files = new(StringComparer.Ordinal);
    private readonly HashSet<string> _warnings = new(StringComparer.Ordinal);

    // The keys that are set go on top of the defaults. The file does not have to exist: stdin is
    // looked up under a made-up name.
    public FormatOptions OptionsFor(string path, FormatOptions defaults)
    {
        var properties = PropertiesFor(path);
        var options = defaults;

        if (Read(properties, "indent_style", ParseIndentStyle) is { } style)
        {
            options = options with { IndentStyle = style };
        }

        // One tab is one level, so with tabs the width of a tab is what a level takes up.
        var size = Read(properties, "indent_size", ParseIndentSize);
        var tabWidth = Read(properties, "tab_width", ParseNumber);
        var indent = options.IndentStyle == IndentStyle.Tab || size == 0 ? tabWidth ?? size : size;
        if (indent is > 0)
        {
            options = options with { IndentSize = indent.Value };
        }

        if (Read(properties, "max_line_length", ParseLineLength) is { } length)
        {
            options = options with { MaxLineLength = length };
        }

        if (Read(properties, "end_of_line", ParseEndOfLine) is { } endOfLine)
        {
            options = options with { EndOfLine = endOfLine };
        }

        if (Read(properties, "insert_final_newline", ParseBoolean) is { } finalNewline)
        {
            options = options with { InsertFinalNewline = finalNewline };
        }

        if (Read(properties, "trim_trailing_whitespace", ParseBoolean) is { } trim)
        {
            options = options with { TrimTrailingWhitespace = trim };
        }

        return options;
    }

    private Dictionary<string, Property> PropertiesFor(string path)
    {
        var applicable = new Stack<(string Folder, ConfigFile File)>();
        for (var folder = Path.GetDirectoryName(path); folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (Load(folder) is { } file)
            {
                applicable.Push((folder, file));
                if (file.IsRoot)
                {
                    break;
                }
            }
        }

        // Outermost first, so that closer files and later sections win.
        var properties = new Dictionary<string, Property>(StringComparer.OrdinalIgnoreCase);
        foreach (var (folder, file) in applicable)
        {
            var relative = Path.GetRelativePath(folder, path).Replace(Path.DirectorySeparatorChar, '/');
            foreach (var section in file.Sections)
            {
                if (!section.Glob.IsMatch(relative))
                {
                    continue;
                }

                foreach (var property in section.Properties)
                {
                    properties[property.Key] = property;
                }
            }
        }

        return properties;
    }

    // Null when the key is not set, or set to something unusable, which is warned about.
    private T? Read<T>(Dictionary<string, Property> properties, string key, Func<string, T?> parse)
        where T : struct
    {
        if (!properties.TryGetValue(key, out var property)
            || property.Value.Equals("unset", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var value = parse(property.Value.ToLowerInvariant());
        if (value is null)
        {
            var warning = $"{property.File}:{property.Line}: warning: unusable value '{property.Value}' "
                + $"for {key}; using the default.";
            if (_warnings.Add(warning))
            {
                warn(warning);
            }
        }

        return value;
    }

    private static IndentStyle? ParseIndentStyle(string value) => value switch
    {
        "space" => IndentStyle.Space,
        "tab" => IndentStyle.Tab,
        _ => null,
    };

    private static EndOfLine? ParseEndOfLine(string value) => value switch
    {
        "lf" => EndOfLine.Lf,
        "crlf" => EndOfLine.CrLf,
        "cr" => EndOfLine.Cr,
        _ => null,
    };

    private static bool? ParseBoolean(string value) => value switch
    {
        "true" => true,
        "false" => false,
        _ => null,
    };

    private static int? ParseNumber(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0
            ? number
            : null;

    // Zero stands for "tab": as wide as tab_width says.
    private static int? ParseIndentSize(string value) => value == "tab" ? 0 : ParseNumber(value);

    private static int? ParseLineLength(string value) => value == "off" ? int.MaxValue : ParseNumber(value);

    private ConfigFile? Load(string folder)
    {
        if (!_files.TryGetValue(folder, out var file))
        {
            var path = Path.Combine(folder, ".editorconfig");
            file = File.Exists(path) ? Parse(path, File.ReadAllLines(path)) : null;
            _files[folder] = file;
        }

        return file;
    }

    private static ConfigFile Parse(string path, string[] lines)
    {
        var isRoot = false;
        var sections = new List<Section>();
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0 || line[0] is '#' or ';')
            {
                continue;
            }

            if (line[0] == '[' && line[^1] == ']')
            {
                sections.Add(new Section(new EditorConfigGlob(line[1..^1]), []));
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator < 0)
            {
                continue;
            }

            var key = line[..separator].Trim().ToLowerInvariant();
            var value = line[(separator + 1)..].Trim();
            if (sections.Count > 0)
            {
                sections[^1].Properties.Add(new Property(key, value, path, i + 1));
            }
            else if (key == "root")
            {
                isRoot = value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
        }

        return new ConfigFile(isRoot, sections);
    }

    private sealed record ConfigFile(bool IsRoot, List<Section> Sections);

    private sealed record Section(EditorConfigGlob Glob, List<Property> Properties);

    private sealed record Property(string Key, string Value, string File, int Line);
}
