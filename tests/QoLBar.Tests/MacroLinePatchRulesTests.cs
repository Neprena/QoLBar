using QoLBar;

namespace QoLBar.Tests;

public class MacroLinePatchRulesTests
{
    private const int MinLines = 15;
    private const int MaxLines = 30;

    [Theory]
    [InlineData(1, 15, true)]   // the game's own limit
    [InlineData(1, 20, true)]   // left extended by a run that did not restore it
    [InlineData(1, 30, true)]   // the extended limit
    [InlineData(0, 15, false)]  // not found
    [InlineData(2, 15, false)]  // ambiguous: the first match could be unrelated code
    [InlineData(1, 14, false)]  // the pattern matched somewhere else
    [InlineData(1, 31, false)]
    [InlineData(1, 0x8B, false)] // an opcode byte, not a line count
    public void IsPlausible(int matchCount, byte lineCount, bool expected)
        => Assert.Equal(expected, MacroLinePatchRules.IsPlausible(matchCount, lineCount, MinLines, MaxLines));
}
