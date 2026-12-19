using System;

namespace Groom.Core;

public abstract class PositionedException : Exception
{
    protected PositionedException(string message, int offset, int length) : base(message)
    {
        Offset = offset;
        Length = length;
    }

    public int Offset { get; }
    public int Length { get; }
}
