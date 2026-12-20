using Groom.Core;
using Xunit;
using static Groom.Core.Doc;

namespace Groom.Tests.Core;

public class DocRendererTests
{
    private static string Render(
        Doc doc,
        int lineWidth = 80,
        int indentSize = 4,
        bool useTabs = false,
        EndOfLine endOfLine = EndOfLine.Lf,
        bool finalNewLine = false,
        bool trimTrailingWhitespace = true
    ) =>
        Renderer.Render(doc, new FormatOptions
        {
            MaxLineLength = lineWidth,
            IndentSize = indentSize,
            IndentStyle = useTabs ? IndentStyle.Tab : IndentStyle.Space,
            EndOfLine = endOfLine,
            InsertFinalNewline = finalNewLine,
            TrimTrailingWhitespace = trimTrailingWhitespace
        });

    // A bracketed, comma-separated list, shaped the way a printer would build it.
    private static Doc List(params Doc[] items)
    {
        var parts = new System.Collections.Generic.List<Doc>();
        for (var i = 0; i < items.Length; i++)
        {
            if (i > 0)
            {
                parts.Add(Text(","));
                parts.Add(Line);
            }

            parts.Add(items[i]);
        }

        return Group(Concat(Text("["), Indent(Concat(SoftLine, Concat([.. parts]))), SoftLine, Text("]")));
    }

    // Text and concatenation

    [Fact]
    public void EmptyRendersNothing() => Assert.Equal("", Render(Empty));

    [Fact]
    public void TextIsPrintedAsIs() => Assert.Equal("  a  b ", Render(Text("  a  b "), trimTrailingWhitespace: false));

    [Fact]
    public void ConcatJoinsItsPartsWithoutSeparators() =>
        Assert.Equal("abc", Render(Concat(Text("a"), Concat(Text("b"), Text("c")))));

    [Fact]
    public void EmptyConcatRendersNothing() => Assert.Equal("", Render(Concat()));

    [Fact]
    public void TextLongerThanTheWidthIsNotSplit() => Assert.Equal("abcdefgh", Render(Text("abcdefgh"), lineWidth: 3));

    // Flat groups

    [Fact]
    public void LineInAFittingGroupIsASpace() =>
        Assert.Equal("a b", Render(Group(Concat(Text("a"), Line, Text("b")))));

    [Fact]
    public void SoftLineInAFittingGroupIsNothing() =>
        Assert.Equal("ab", Render(Group(Concat(Text("a"), SoftLine, Text("b")))));

    [Fact]
    public void ListThatFitsStaysOnOneLine() =>
        Assert.Equal("[1, 2, 3]", Render(List(Text("1"), Text("2"), Text("3"))));

    // Width boundary

    [Fact]
    public void GroupExactlyAsWideAsTheLineStaysFlat() =>
        Assert.Equal("[1, 2, 3]", Render(List(Text("1"), Text("2"), Text("3")), lineWidth: 9));

    [Fact]
    public void GroupOneWiderThanTheLineBreaks() =>
        Assert.Equal("[\n    1,\n    2,\n    3\n]", Render(List(Text("1"), Text("2"), Text("3")), lineWidth: 8));

    [Fact]
    public void TextBeforeAGroupCountsTowardsTheWidth() =>
        Assert.Equal("key: [\n    1,\n    2\n]", Render(Concat(Text("key: "), List(Text("1"), Text("2"))), lineWidth: 10));

    [Fact]
    public void TextAfterAGroupOnTheSameLineCountsTowardsTheWidth() =>
        Assert.Equal("[\n    1,\n    2\n],", Render(Concat(List(Text("1"), Text("2")), Text(",")), lineWidth: 6));

    [Fact]
    public void TextAfterTheNextPossibleBreakDoesNotCount() =>
        Assert.Equal(
            "[1, 2]\nlong tail",
            Render(Concat(List(Text("1"), Text("2")), HardLine, Text("long tail")), lineWidth: 9));

    // Broken groups

    [Fact]
    public void EveryLineDirectlyInABrokenGroupBreaks() =>
        Assert.Equal("aaaa\nbbbb\ncccc", Render(Group(Concat(Text("aaaa"), Line, Text("bbbb"), Line, Text("cccc"))), lineWidth: 10));

    [Fact]
    public void LineOutsideAnyGroupBreaks() => Assert.Equal("a\nb", Render(Concat(Text("a"), Line, Text("b"))));

    [Fact]
    public void SoftLineOutsideAnyGroupBreaks() => Assert.Equal("a\nb", Render(Concat(Text("a"), SoftLine, Text("b"))));

    [Fact]
    public void NestedGroupThatFitsStaysFlatInABrokenParent() =>
        Assert.Equal(
            "[\n    11111,\n    [2, 3]\n]",
            Render(List(Text("11111"), List(Text("2"), Text("3"))), lineWidth: 12));

    [Fact]
    public void NestedGroupThatDoesNotFitBreaksToo() =>
        Assert.Equal(
            "[\n    1,\n    [\n        2222,\n        3333\n    ]\n]",
            Render(List(Text("1"), List(Text("2222"), Text("3333"))), lineWidth: 12));

    [Fact]
    public void SiblingGroupsDecideIndependently() =>
        Assert.Equal(
            "[\n    [1],\n    [\n        222222,\n        3\n    ]\n]",
            Render(List(List(Text("1")), List(Text("222222"), Text("3"))), lineWidth: 12));

    // Indentation

    [Fact]
    public void IndentAffectsOnlyLineBreaks() => Assert.Equal("ab", Render(Concat(Text("a"), Indent(Text("b")))));

    [Fact]
    public void IndentsAccumulate() =>
        Assert.Equal("a\n    b\n        c\nd", Render(Concat(
            Text("a"),
            Indent(Concat(HardLine, Text("b"), Indent(Concat(HardLine, Text("c"))))),
            HardLine,
            Text("d"))));

    [Fact]
    public void IndentSizeSetsTheNumberOfSpaces() =>
        Assert.Equal("a\n  b", Render(Concat(Text("a"), Indent(Concat(HardLine, Text("b")))), indentSize: 2));

    [Fact]
    public void TabsIndentWithOneTabPerLevel() =>
        Assert.Equal("a\n\tb\n\t\tc", Render(
            Concat(Text("a"), Indent(Concat(HardLine, Text("b"), Indent(Concat(HardLine, Text("c")))))),
            useTabs: true));

    [Fact]
    public void IndentationCountsTowardsTheWidth() =>
        Assert.Equal(
            "a\n    [\n        1,\n        2\n    ]",
            Render(Concat(Text("a"), Indent(Concat(HardLine, List(Text("1"), Text("2"))))), lineWidth: 9));

    [Fact]
    public void ATabCountsAsIndentSizeColumns() =>
        Assert.Equal(
            "a\n\t[\n\t\t1,\n\t\t2\n\t]",
            Render(Concat(Text("a"), Indent(Concat(HardLine, List(Text("1"), Text("2"))))), lineWidth: 9, useTabs: true));

    // Hard lines

    [Fact]
    public void HardLineAlwaysBreaks() =>
        Assert.Equal("a\nb", Render(Group(Concat(Text("a"), HardLine, Text("b")))));

    [Fact]
    public void HardLineBreaksItsGroup() =>
        Assert.Equal("a\nb\nc", Render(Group(Concat(Text("a"), Line, Text("b"), HardLine, Text("c")))));

    [Fact]
    public void HardLineBreaksEveryEnclosingGroup() =>
        Assert.Equal(
            "a\nb\n    c\n    d",
            Render(Group(Concat(Text("a"), Line, Group(Concat(Text("b"), Indent(Concat(Line, Text("c"), HardLine, Text("d")))))))));

    [Fact]
    public void HardLineDoesNotBreakASiblingGroup() =>
        Assert.Equal("a b\nc\nd", Render(Concat(
            Group(Concat(Text("a"), Line, Text("b"))),
            HardLine,
            Group(Concat(Text("c"), HardLine, Text("d"))))));

    // Whitespace and line endings

    [Fact]
    public void BlankLinesHaveNoIndentation() =>
        Assert.Equal("a\n\n    b", Render(Concat(Text("a"), Indent(Concat(HardLine, HardLine, Text("b"))))));

    [Fact]
    public void ATrailingLineBreakHasNoIndentation() =>
        Assert.Equal("a\n", Render(Concat(Text("a"), Indent(HardLine))));

    [Theory]
    [InlineData(EndOfLine.Lf, "\n")]
    [InlineData(EndOfLine.CrLf, "\r\n")]
    [InlineData(EndOfLine.Cr, "\r")]
    public void LineBreaksUseTheConfiguredLineEnding(EndOfLine endOfLine, string lineEnding) =>
        Assert.Equal(
            $"[{lineEnding}    1,{lineEnding}    2{lineEnding}]",
            Render(List(Text("1"), Text("2")), lineWidth: 4, endOfLine: endOfLine));

    // Trailing whitespace

    [Theory]
    [InlineData("a ")]
    [InlineData("a   ")]
    [InlineData("a\t")]
    public void TrailingWhitespaceBeforeALineBreakIsTrimmed(string text) =>
        Assert.Equal("a\nb", Render(Concat(Text(text), HardLine, Text("b"))));

    [Fact]
    public void TrailingWhitespaceAtTheEndIsTrimmed() => Assert.Equal("a", Render(Text("a \t ")));

    [Fact]
    public void TrailingWhitespaceIsKeptWhenTrimmingIsOff() =>
        Assert.Equal("a \nb ", Render(Concat(Text("a "), HardLine, Text("b ")), trimTrailingWhitespace: false));

    [Fact]
    public void BlankLinesKeepTheirIndentationWhenTrimmingIsOff() =>
        Assert.Equal(
            "a\n    \n    b",
            Render(Concat(Text("a"), Indent(Concat(HardLine, HardLine, Text("b")))), trimTrailingWhitespace: false));

    // Final line break

    [Theory]
    [InlineData(EndOfLine.Lf, "\n")]
    [InlineData(EndOfLine.CrLf, "\r\n")]
    [InlineData(EndOfLine.Cr, "\r")]
    public void AFinalLineBreakIsAddedWithTheConfiguredLineEnding(EndOfLine endOfLine, string lineEnding) =>
        Assert.Equal($"a{lineEnding}", Render(Text("a"), endOfLine: endOfLine, finalNewLine: true));

    [Fact]
    public void NoSecondFinalLineBreakIsAdded() =>
        Assert.Equal("a\n", Render(Concat(Text("a"), HardLine), finalNewLine: true));

    [Fact]
    public void NoSecondFinalLineBreakIsAddedAfterAnIndentedOne() =>
        Assert.Equal("a\n", Render(Concat(Text("a"), Indent(HardLine)), finalNewLine: true));

    [Fact]
    public void AnEmptyDocGetsNoFinalLineBreak() => Assert.Equal("", Render(Empty, finalNewLine: true));

    // Robustness

    [Fact]
    public void RenderingTheSameDocTwiceGivesTheSameResult()
    {
        var doc = List(Text("1"), List(Text("2"), Text("3")));

        Assert.Equal(Render(doc, lineWidth: 8), Render(doc, lineWidth: 8));
    }
}
