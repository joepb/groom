using System;
using System.Collections.Generic;
using System.Text;
using static Groom.Core.Doc;

namespace Groom.Core;

internal static class Renderer
{
    public static string Render(Doc document, FormatOptions options)
    {
        var indentChunk = options.IndentStyle == IndentStyle.Tab ? "\t" : new string(' ', options.IndentSize);

        // Auto is resolved from the source before rendering; a document on its own has nothing to go by.
        var newLine = options.EndOfLine switch
        {
            EndOfLine.CrLf => "\r\n",
            EndOfLine.Cr => "\r",
            _ => "\n"
        };

        var sb = new StringBuilder();
        var remaining = options.MaxLineLength;

        var stack = new Stack<Frame>([new Frame(document, 0, Mode.Break)]);

        while (stack.Count > 0)
        {
            var (doc, level, mode) = stack.Pop();
            switch (doc)
            {
                case DocText text:
                    sb.Append(text.Value);
                    remaining -= text.Value.Length;
                    break;
                case DocConcat concat:
                    for (int i = concat.Parts.Count - 1; i >= 0; i--)
                        stack.Push(new Frame(concat.Parts[i], level, mode));
                    break;
                case DocIndent indent:
                    stack.Push(new Frame(indent.Inner, level + 1, mode));
                    break;
                case DocGroup group:
                    var inner = new Frame(group.Inner, level, Mode.Flat);
                    var fits = mode == Mode.Flat || Fits(inner, stack, remaining);
                    stack.Push(fits ? inner : inner with { Mode = Mode.Break });
                    break;
                case DocLine line:
                    switch (mode)
                    {
                        case Mode.Flat:
                            sb.Append(line.Flat);
                            remaining -= line.Flat.Length;
                            break;
                        case Mode.Break:
                            if (options.TrimTrailingWhitespace)
                                TrimEnd(sb);
                            sb.Append(newLine);
                            remaining = options.MaxLineLength;
                            for (int i = 0; i < level; i++)
                            {
                                sb.Append(indentChunk);
                                remaining -= options.IndentSize;
                            }
                            break;
                        default:
                            throw new InvalidOperationException($"Mode {mode} is unexpected");
                    }
                    break;
                case DocHardLine:
                    if (options.TrimTrailingWhitespace)
                        TrimEnd(sb);
                    sb.Append(newLine);
                    remaining = options.MaxLineLength;
                    for (int i = 0; i < level; i++)
                    {
                        sb.Append(indentChunk);
                        remaining -= options.IndentSize;
                    }
                    break;
                default:
                    throw new InvalidOperationException($"Document element {doc.GetType()} is unexpected");
            }
        }

        if (options.TrimTrailingWhitespace)
            TrimEnd(sb);

        if (options.InsertFinalNewline && sb.Length > 0 && sb[sb.Length - 1] is not ('\n' or '\r'))
            sb.Append(newLine);

        return sb.ToString();
    }

    private static void TrimEnd(StringBuilder sb)
    {
        var length = sb.Length;
        while (length > 0 && sb[length - 1] is ' ' or '\t')
            length--;
        sb.Length = length;
    }

    private static bool Fits(Frame group, Stack<Frame> rest, int remaining)
    {
        var pending = new Stack<Frame>([group]);
        using var after = rest.GetEnumerator(); // top first, doesn't pop

        while (remaining >= 0)
        {
            if (pending.Count == 0)
            {
                if (!after.MoveNext()) return true;   // nothing left
                pending.Push(after.Current);
            }

            var (doc, level, mode) = pending.Pop();
            switch (doc)
            {
                case DocText text:
                    remaining -= text.Value.Length;
                    break;
                case DocConcat concat:
                    for (var i = concat.Parts.Count - 1; i >= 0; i--)
                        pending.Push(new Frame(concat.Parts[i], level, mode));
                    break;
                case DocIndent indent:
                    pending.Push(new Frame(indent.Inner, level, mode));
                    break;
                case DocGroup inner:
                    pending.Push(new Frame(inner.Inner, level, mode));
                    break;
                case DocLine line:
                    if (mode == Mode.Break) return true;
                    remaining -= line.Flat.Length;
                    break;
                case DocHardLine:
                    return mode == Mode.Break;
            }
        }

        return false;
    }

    enum Mode
    {
        Flat, Break
    }
    readonly record struct Frame(Doc Doc, int Level, Mode Mode);
}
