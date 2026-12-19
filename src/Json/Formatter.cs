using Groom.Core;

namespace Groom.Json;

internal sealed class Formatter : IFormatter
{
    public string Format(string source, FormatOptions options)
    {
        var root = Parser.Parse(source);
        var doc = Printer.Print(root, source);
        var output = Renderer.Render(doc, options);
        return output;
    }
}
