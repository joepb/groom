using System;

namespace Groom.Json;

internal ref struct Lexer
{
  private readonly string _source;
  public Lexer(string source)
  {
    _source = source;
  }

  public readonly string GetValue(Token token)
  {
    return _source.Substring(token.Start, token.Length);
  }

  public Token Next()
  {
    throw new NotImplementedException();
  }
}
