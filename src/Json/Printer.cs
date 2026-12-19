using System.Collections.Generic;
using Groom.Core;

namespace Groom.Json;

internal sealed class Printer
{
    private readonly JsonNode _root;
    private readonly string _source;

    private Printer(JsonNode root, string source)
    {
        _root = root;
        _source = source;
    }

    public static Doc Print(JsonNode root, string source)
    {
        var printer = new Printer(root, source);
        return printer.PrintNode(root);
    }

    private Doc PrintNode(JsonNode node)
    {
        return node switch
        {
            JsonScalar s => Doc.Text(Slice(s.Token)),
            JsonObject o => PrintObject(o),
            JsonArray a => PrintArray(a)
        };
    }

    private Doc PrintObject(JsonObject node)
    {
        if (node.Members.Count == 0)
            return Doc.Text("{}");

        var body = new List<Doc>([node == _root ? Doc.HardLine : Doc.Line]);
        for (int i = 0; i < node.Members.Count; i++)
        {
            if (i > 0)
            {
                body.Add(Doc.Text(","));
                body.Add(i >= 4 ? Doc.HardLine : Doc.Line);
            }
            var (name, value) = node.Members[i];
            body.Add(Doc.Concat(Doc.Text(Slice(name)), Doc.Text(": "), PrintNode(value)));
        }

        return Doc.Group(Doc.Concat(
            Doc.Text("{"),
            Doc.Indent(Doc.Concat([.. body])),
            Doc.Line,
            Doc.Text("}")
        ));
    }

    private Doc PrintArray(JsonArray node)
    {
        if (node.Items.Count == 0)
            return Doc.Text("[]");

        var body = new List<Doc>([node == _root ? Doc.HardLine : Doc.SoftLine]);
        for (int i = 0; i < node.Items.Count; i++)
        {
            if (i > 0)
            {
                body.Add(Doc.Text(","));
                body.Add(i >= 4 ? Doc.HardLine : Doc.Line);
            }
            body.Add(PrintNode(node.Items[i]));
        }

        return Doc.Group(Doc.Concat(
            Doc.Text("["),
            Doc.Indent(Doc.Concat([.. body])),
            Doc.SoftLine,
            Doc.Text("]")
        ));
    }

    private string Slice(Token token) => _source.Substring(token.Start, token.Length);

}
