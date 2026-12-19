using System.IO;
using Groom.Core;

namespace Groom;

public sealed class FileFormat
{
    public static readonly FileFormat Json = new("JSON", new Json.Formatter());

    public string Name { get; }
    public IFormatter Formatter { get; }

    private FileFormat(string name, IFormatter formatter)
    {
        Name = name;
        Formatter = formatter;
    }

    public static FileFormat? FromFilename(string filename)
    {
        return Path.GetExtension(filename).ToLowerInvariant() switch
        {
            ".json" => Json,
            _ => null
        };

    }
}
