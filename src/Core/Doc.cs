using System.Collections.Generic;

namespace Groom.Core;

internal closed class Doc
{
    public static readonly Doc Empty = new DocText("");
    public static Doc Text(string s) => new DocText(s);
    public static Doc Concat(params IEnumerable<Doc> parts) => new DocConcat(parts);
    public static Doc Indent(Doc inner) => new DocIndent(inner);
    public static Doc Group(Doc inner) => new DocGroup(inner);
    public static readonly Doc Line = new DocLine(" ");
    public static readonly Doc SoftLine = new DocLine("");
    public static readonly Doc HardLine = new DocHardLine();

    public sealed class DocText : Doc
    {
        public string Value { get; }
        public DocText(string value)
        {
            Value = value;
        }
    }

    public sealed class DocConcat : Doc
    {
        public IReadOnlyList<Doc> Parts { get; }
        public DocConcat(IEnumerable<Doc> parts)
        {
            Parts = [.. parts];
        }
    }

    public sealed class DocIndent : Doc
    {
        public Doc Inner { get; }
        public DocIndent(Doc inner)
        {
            Inner = inner;
        }
    }

    public sealed class DocGroup : Doc
    {
        public Doc Inner { get; }
        public DocGroup(Doc inner)
        {
            Inner = inner;
        }
    }

    public sealed class DocHardLine : Doc;

    public sealed class DocLine : Doc
    {
        public string Flat { get; }

        public DocLine(string flat)
        {
            Flat = flat;
        }
    }
}
