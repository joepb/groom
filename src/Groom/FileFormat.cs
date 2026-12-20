using System.IO;
using Groom.Core;

namespace Groom;

public sealed class FileFormat
{
    public static readonly FileFormat Json = new("JSON", new Json.Formatter());

    public string Name { get; }
    private readonly IFormatter _formatter;

    private FileFormat(string name, IFormatter formatter)
    {
        Name = name;
        _formatter = formatter;
    }

    public static FileFormat? FromFilename(string filename)
    {
        return Path.GetExtension(filename).ToLowerInvariant() switch
        {
            ".json" => Json,
            _ => null
        };
    }

    public FormatOptions DefaultOptions => _formatter.DefaultOptions;

    public string Format(string source) => Format(source, DefaultOptions);

    public string Format(string source, FormatOptions options) => _formatter.Format(source, options);
}
