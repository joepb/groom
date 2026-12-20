namespace Groom.Core;

public enum EndOfLine
{
    // Whatever the source uses first, or Lf when it has no line break.
    Auto,
    Lf,
    CrLf,
    Cr
}
