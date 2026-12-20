using System;
using System.IO;
using System.Text;

namespace Groom.Cli;

internal sealed record SourceFile(string Text, bool HasByteOrderMark)
{
    // Strict, so that a file in another encoding is an error instead of being damaged on write.
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static SourceFile Read(byte[] bytes)
    {
        var hasByteOrderMark = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        var offset = hasByteOrderMark ? Encoding.UTF8.Preamble.Length : 0;
        return new SourceFile(Utf8.GetString(bytes, offset, bytes.Length - offset), hasByteOrderMark);
    }

    public byte[] Encode(string text)
    {
        var bytes = Utf8.GetBytes(text);
        return HasByteOrderMark ? [.. Encoding.UTF8.Preamble, .. bytes] : bytes;
    }

    // Replaces the file in one step, so an interrupted run cannot leave it half written.
    public static void Write(string path, byte[] bytes)
    {
        var target = new FileInfo(path).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? path;
        var temporary = $"{target}.{Path.GetRandomFileName()}.tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(temporary, File.GetUnixFileMode(target));
            }

            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
