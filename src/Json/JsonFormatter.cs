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

    public override bool TryFormat(string source, FormatOptions options, DiagnosticCallback onDiagnostic, [NotNullWhen(true)] out string? formatted)
    {
        var parsed = Parser.Parse(source, onDiagnostic, out var detectedEndOfLine);
        if (parsed == null)
        {
            formatted = null;
            return false;
        }
        var doc = Printer.Print(parsed, source);
        formatted = Renderer.Render(doc, options.Resolve(detectedEndOfLine));
        return true;
    }
}
