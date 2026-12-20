using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Groom.Core;
using Groom.Json;

namespace Groom;

// The way in: pick the language here, then call Format on it.
public static class Formats
{
    public static Formatter Json { get; } = new JsonFormatter();

    // Declared after the formatters, which have to exist first.
    public static IReadOnlyList<Formatter> All { get; } = Array.AsReadOnly([Json]);

    public static Formatter? FromFilename(string filename)
    {
        var extension = Path.GetExtension(filename);
        return All.FirstOrDefault(format => format.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase));
    }
}
