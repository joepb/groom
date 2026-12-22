using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Groom.Core;

namespace Groom.Json;

internal sealed class JsonFormatter : Formatter
{
    public override string Name => "JSON";

    public override IReadOnlyList<string> Extensions { get; } = Array.AsReadOnly([".json"]);

    public override FormatOptions DefaultOptions { get; } = FormatOptions.Default with { IndentSize = 2 };

    public override string Format(string source, FormatOptions options)
    {
        var reader = new LookaheadReader(source);
        var lexer = new Lexer(reader);
        var parser = new Parser(lexer);
        var node = parser.Parse();
        var printer = new Printer(node, source);
        var doc = printer.Print();
        return Renderer.Render(doc, options.Resolve(reader.DetectedEndOfLine));

    }
}
