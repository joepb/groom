using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Groom.Cli;

// One .gitignore or .groomignore, following the pattern rules of gitignore(5).
internal sealed class IgnoreFile
{
    public static readonly IgnoreFile Empty = new([]);

    private readonly List<Rule> _rules;

    private IgnoreFile(List<Rule> rules) => _rules = rules;

    public static IgnoreFile Load(string path) => File.Exists(path) ? Parse(File.ReadAllLines(path)) : Empty;

    public static IgnoreFile Parse(IEnumerable<string> lines)
    {
        var rules = new List<Rule>();
        foreach (var line in lines)
        {
            if (ParseRule(line) is { } rule)
            {
                rules.Add(rule);
            }
        }

        return new IgnoreFile(rules);
    }

    // The path is relative to the folder of this file and uses '/'. Null means no rule says anything.
    public Rule? Match(string path, bool isDirectory)
    {
        for (var i = _rules.Count - 1; i >= 0; i--)
        {
            var rule = _rules[i];
            if ((isDirectory || !rule.DirectoryOnly) && rule.Pattern.IsMatch(path))
            {
                return rule;
            }
        }

        return null;
    }

    private static Rule? ParseRule(string line)
    {
        var pattern = TrimTrailingSpaces(line);
        if (pattern.StartsWith('#'))
        {
            return null;
        }

        var negated = pattern.StartsWith('!');
        if (negated)
        {
            pattern = pattern[1..];
        }

        var directoryOnly = pattern.EndsWith('/');
        pattern = pattern.TrimEnd('/');

        // A slash before the end ties the pattern to the folder of the ignore file.
        var anchored = pattern.Contains('/');
        if (pattern.StartsWith('/'))
        {
            pattern = pattern[1..];
        }

        if (pattern.Length == 0)
        {
            return null;
        }

        var expression = (anchored ? @"\A" : @"\A(?:.*/)?") + ToExpression(pattern) + @"\z";
        var options = RegexOptions.CultureInvariant;
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            options |= RegexOptions.IgnoreCase;
        }

        try
        {
            return new Rule(new Regex(expression, options), negated, directoryOnly, TrimTrailingSpaces(line));
        }
        catch (ArgumentException)
        {
            // Git skips a pattern it cannot read, such as [z-a].
            return null;
        }
    }

    private static string TrimTrailingSpaces(string line)
    {
        var length = line.Length;
        while (length > 0 && line[length - 1] == ' ' && !(length > 1 && line[length - 2] == '\\'))
        {
            length--;
        }

        return line[..length];
    }

    private static string ToExpression(string pattern)
    {
        var expression = new StringBuilder();
        var i = 0;
        while (i < pattern.Length)
        {
            var c = pattern[i];
            if (c == '*')
            {
                var end = i;
                while (end < pattern.Length && pattern[end] == '*')
                {
                    end++;
                }

                // Two asterisks cross folders only when they make up a whole segment.
                var wholeSegment = end - i > 1
                    && (i == 0 || pattern[i - 1] == '/')
                    && (end == pattern.Length || pattern[end] == '/');
                if (!wholeSegment)
                {
                    expression.Append("[^/]*");
                }
                else if (end == pattern.Length)
                {
                    expression.Append(".*");
                }
                else
                {
                    expression.Append("(?:.*/)?");
                    end++;
                }

                i = end;
            }
            else if (c == '?')
            {
                expression.Append("[^/]");
                i++;
            }
            else if (c == '[' && ClassEnd(pattern, i) is var close && close > 0)
            {
                var negated = pattern[i + 1] is '!' or '^';
                var body = pattern[(i + (negated ? 2 : 1))..close].Replace(@"\", @"\\").Replace("[", @"\[");
                expression.Append(negated ? "[^/" : "[").Append(body).Append(']');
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

    // The index of the closing bracket, or -1. A ']' right after the opening is part of the class.
    private static int ClassEnd(string pattern, int open)
    {
        var first = open + 1;
        if (first < pattern.Length && pattern[first] is '!' or '^')
        {
            first++;
        }

        return first + 1 < pattern.Length ? pattern.IndexOf(']', first + 1) : -1;
    }

    // Line is the pattern as written, to tell the user which one applied.
    internal sealed record Rule(Regex Pattern, bool Negated, bool DirectoryOnly, string Line);
}
