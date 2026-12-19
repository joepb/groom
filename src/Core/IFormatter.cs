namespace Groom.Core;

public interface IFormatter
{
    string Format(string source, FormatOptions options);
}
