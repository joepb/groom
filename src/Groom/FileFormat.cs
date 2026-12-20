using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Groom.Core;

namespace Groom;

public sealed class FileFormat
{
    public static readonly FileFormat Json = new(new Json.Formatter());

    // Declared after the formats, which have to exist first.
    public static IReadOnlyList<FileFormat> All { get; } = [Json];

    private readonly IFormatter _formatter;

    private FileFormat(IFormatter formatter) => _formatter = formatter;

    public string Name => _formatter.Name;

    // With the leading dot, in lower case.
    public IReadOnlyList<string> Extensions => _formatter.Extensions;

    public static FileFormat? FromFilename(string filename)
    {
        var extension = Path.GetExtension(filename);
        return All.FirstOrDefault(format => format.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase));
    }

    public FormatOptions DefaultOptions => _formatter.DefaultOptions;

    public string Format(string source) => Format(source, DefaultOptions);

    public string Format(string source, FormatOptions options) => _formatter.Format(source, options);
}
