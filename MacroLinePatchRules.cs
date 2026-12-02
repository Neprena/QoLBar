namespace QoLBar;

// Kept free of Dalamud types so it can be tested outside the game
public static class MacroLinePatchRules
{
    // A macro line count patch is only trusted when its signature matches a single place and the byte there
    // is a line count QoLBar could have written; anything else would patch unrelated game code.
    public static bool IsPlausible(int matchCount, byte lineCount, int minLines, int maxLines)
        => matchCount == 1 && lineCount >= minLines && lineCount <= maxLines;
}
