using System.IO;

namespace Groom.Cli;

// Everything the CLI touches outside the file system, so tests can supply their own.
internal sealed record CliContext(Stream Input, Stream Output, TextWriter Error, string WorkingDirectory)
{
    public void WriteLine(string line) => Output.Write(System.Text.Encoding.UTF8.GetBytes(line + "\n"));
}
