using Groom.Core;

namespace Groom.Json;

internal readonly record struct Token(TokenKind Kind, Span Span);
