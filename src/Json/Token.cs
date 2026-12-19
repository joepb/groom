namespace Groom.Json;

internal readonly struct Token
{
  public required TokenKind Kind { get; init; }
  public required int Start { get; init; }
  public required int Length { get; init; }
}
