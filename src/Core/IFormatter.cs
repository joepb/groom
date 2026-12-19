namespace Groom.Core;

internal interface IFormatter
{
    string Format(string source, FormatOptions options);
}
