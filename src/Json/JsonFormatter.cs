using System;
using System.Collections.Generic;
using Groom.Core;

namespace Groom.Json;

internal sealed class JsonFormatter : Formatter
{
    public override string Name => "JSON";

    public override IReadOnlyList<string> Extensions { get; } = Array.AsReadOnly([".json"]);

    public override FormatOptions DefaultOptions { get; } = FormatOptions.Default with { IndentSize = 2 };

    public override string Format(string source, FormatOptions options)
    {
        var parsed = Parser.Parse(source);
        var doc = Printer.Print(parsed.Root, source);
        var output = Renderer.Render(doc, options.Resolve(parsed.FirstEndOfLine));
        return output;
    }
}
