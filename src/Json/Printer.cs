using System.Collections.Generic;
using Groom.Core;
using static Groom.Core.Doc;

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
            JsonScalar s => Text(Slice(s.Token)),
            JsonObject o => PrintObject(o),
            JsonArray a => PrintArray(a)
        };
    }

    private Doc PrintObject(JsonObject node)
    {
        if (node.Members.Count == 0)
            return Text("{}");

        var body = new List<Doc>([node == _root ? HardLine : Line]);
        for (int i = 0; i < node.Members.Count; i++)
        {
            if (i > 0)
            {
                body.Add(Text(","));
                body.Add(i >= 4 ? HardLine : Line);
            }
            var (name, value) = node.Members[i];
            body.Add(Concat(Text(Slice(name)), Text(": "), PrintNode(value)));
        }

        return Group(Concat(
            Text("{"),
            Indent(Concat([.. body])),
            Line,
            Text("}")
        ));
    }

    private Doc PrintArray(JsonArray node)
    {
        if (node.Items.Count == 0)
            return Text("[]");

        var body = new List<Doc>([node == _root ? HardLine : SoftLine]);
        for (int i = 0; i < node.Items.Count; i++)
        {
            if (i > 0)
            {
                body.Add(Text(","));
                body.Add(i >= 4 ? HardLine : Line);
            }
            body.Add(PrintNode(node.Items[i]));
        }

        return Group(Concat(
            Text("["),
            Indent(Concat([.. body])),
            SoftLine,
            Text("]")
        ));
    }

    private string Slice(Token token) => _source.Substring(token.Offset, token.Length);

}
