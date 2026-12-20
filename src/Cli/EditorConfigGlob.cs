using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Groom.Cli;

// The pattern of one section header, as described by the EditorConfig specification.
internal sealed class EditorConfigGlob
{
    private readonly Regex? _expression;
    private readonly List<(int Low, int High)> _ranges = [];

    public EditorConfigGlob(string pattern)
    {
        // A pattern with a slash is relative to the file's folder; without one it matches a name anywhere.
        var anchored = pattern.Contains('/');
        if (pattern.StartsWith('/'))
        {
            pattern = pattern[1..];
        }

        var options = RegexOptions.CultureInvariant;
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            options |= RegexOptions.IgnoreCase;
        }

        try
        {
            var expression = (anchored ? @"\A" : @"\A(?:.*/)?") + Translate(pattern) + @"\z";
            _expression = new Regex(expression, options);
        }
        catch (ArgumentException)
        {
            // An unreadable pattern, such as [z-a], matches nothing.
        }
    }

    // The path is relative to the folder of the .editorconfig and uses '/'.
    public bool IsMatch(string path)
    {
        if (_expression?.Match(path) is not { Success: true } match)
        {
            return false;
        }

        for (var i = 0; i < _ranges.Count; i++)
        {
            var group = match.Groups[$"n{i}"];
            if (group.Success
                && (!int.TryParse(group.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                    || number < _ranges[i].Low || number > _ranges[i].High))
            {
                return false;
            }
        }

        return true;
    }

    private string Translate(string pattern)
    {
        var expression = new StringBuilder();
        var i = 0;
        while (i < pattern.Length)
        {
            var c = pattern[i];
            if (string.CompareOrdinal(pattern, i, "/**/", 0, 4) == 0)
            {
                expression.Append("(?:/|/.*/)");
                i += 4;
            }
            else if (i == 0 && pattern.StartsWith("**/", StringComparison.Ordinal))
            {
                expression.Append("(?:.*/)?");
                i += 3;
            }
            else if (c == '*')
            {
                var crossesFolders = i + 1 < pattern.Length && pattern[i + 1] == '*';
                expression.Append(crossesFolders ? ".*" : "[^/]*");
                i += crossesFolders ? 2 : 1;
            }
            else if (c == '?')
            {
                expression.Append("[^/]");
                i++;
            }
            else if (c == '[' && pattern.IndexOf(']', i + 1) is var end && end > i + 1)
            {
                var negated = pattern[i + 1] == '!';
                var body = pattern[(i + (negated ? 2 : 1))..end].Replace(@"\", @"\\").Replace("[", @"\[");
                expression.Append(negated ? "[^/" : "[").Append(body).Append(']');
                i = end + 1;
            }
            else if (c == '{' && ClosingBrace(pattern, i, out var alternatives) is var close && close > 0)
            {
                AppendBraces(expression, alternatives);
                i = close + 1;
            }
            else
            {
                if (c == '\\' && i + 1 < pattern.Length)
                {
                    c = pattern[++i];
                }

                expression.Append(Regex.Escape(c.ToString()));
                i++;
            }
        }

        return expression.ToString();
    }

    // {a,b} is a choice and {1..9} a number range. Anything else in braces is literal text.
    private void AppendBraces(StringBuilder expression, List<string> alternatives)
    {
        if (alternatives.Count > 1)
        {
            expression.Append("(?:");
            for (var i = 0; i < alternatives.Count; i++)
            {
                expression.Append(i > 0 ? "|" : "").Append(Translate(alternatives[i]));
            }

            expression.Append(')');
            return;
        }

        var bounds = alternatives[0].Split(["..",], StringSplitOptions.None);
        if (bounds.Length == 2
            && int.TryParse(bounds[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var low)
            && int.TryParse(bounds[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var high))
        {
            expression.Append($"(?<n{_ranges.Count}>[+-]?[0-9]+)");
            _ranges.Add((low, high));
            return;
        }

        expression.Append(@"\{").Append(Translate(alternatives[0])).Append(@"\}");
    }

    // The index of the matching brace, or -1, and the text between them split at its top-level commas.
    private static int ClosingBrace(string pattern, int open, out List<string> alternatives)
    {
        alternatives = [];
        var depth = 0;
        var start = open + 1;
        for (var i = open; i < pattern.Length; i++)
        {
            switch (pattern[i])
            {
                case '\\':
                    i++;
                    break;
                case '{':
                    depth++;
                    break;
                case ',' when depth == 1:
                    alternatives.Add(pattern[start..i]);
                    start = i + 1;
                    break;
                case '}' when --depth == 0:
                    alternatives.Add(pattern[start..i]);
                    return i;
            }
        }

        return -1;
    }
}
