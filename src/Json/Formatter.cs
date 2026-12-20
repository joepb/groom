using System;
using System.Collections.Generic;
using Groom.Core;

namespace Groom.Json;

internal sealed class Formatter : IFormatter
{
    public string Name => "JSON";

    public IReadOnlyList<string> Extensions { get; } = Array.AsReadOnly([".json"]);

    public FormatOptions DefaultOptions { get; } = FormatOptions.Default with { IndentSize = 2 };

    public string Format(string source, FormatOptions options)
    {
        var parsed = Parser.Parse(source);
        var doc = Printer.Print(parsed.Root, source);
        var output = Renderer.Render(doc, options.Resolve(parsed.FirstEndOfLine));
        return output;
    }
}
