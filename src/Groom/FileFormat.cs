using System;
using System.IO;
using Groom.Core;

namespace Groom;

public sealed class FileFormat
{
    public static readonly FileFormat Json = new("JSON", new Json.Formatter());

    public string Name { get; }
    private readonly IFormatter _formatter;

    private FileFormat(string name, IFormatter formatter)
    {
        Name = name;
        _formatter = formatter;
    }

    public static FileFormat? FromFilename(string filename)
    {
        return Path.GetExtension(filename).ToLowerInvariant() switch
        {
            ".json" => Json,
            _ => null
        };
    }

    public string Format(string source, FormatOptions options)
    {
        if (source is null)
            throw new ArgumentNullException(nameof(source));

        // Resolved here, so that no printer ever sees the source's line breaks.
        if (options.EndOfLine == EndOfLine.Auto)
            options = options with { EndOfLine = FirstEndOfLine(source) };

        return _formatter.Format(source, options);
    }

    private static EndOfLine FirstEndOfLine(string source)
    {
        var index = source.IndexOfAny(['\r', '\n']);
        if (index < 0 || source[index] == '\n')
            return EndOfLine.Lf;

        return index + 1 < source.Length && source[index + 1] == '\n' ? EndOfLine.CrLf : EndOfLine.Cr;
    }
}
