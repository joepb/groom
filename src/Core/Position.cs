using System;

namespace Groom.Core;

internal readonly record struct Position(int Offset, int Line, int Column);
