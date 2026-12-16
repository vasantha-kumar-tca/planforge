namespace PlanForge.Agents.Presentation.Fitting;

/// <summary>
/// How wide a character is, in em (one em is the font size). The values are at or above Arial, Calibri, Aptos and Segoe UI, so a
/// text that fits by this table also fits when PowerPoint shows a substitute for the deck font (ADR 0056).
/// </summary>
internal static class CharacterWidths
{
    /// <summary>Bold text is this much wider than regular text.</summary>
    public const double BoldFactor = 1.08;

    /// <summary>Every width is multiplied by this safety margin.</summary>
    public const double SafetyMargin = 1.06;

    private const string NarrowCharacters = " ijlI'.,:;!|()[]";
    private const string MediumCharacters = "ftr/";
    private const string WideCharacters = "MW@%";

    /// <summary>The width of <paramref name="character"/> in em, before the bold factor and the safety margin.</summary>
    public static double Em(char character)
    {
        if (NarrowCharacters.Contains(character, StringComparison.Ordinal))
        {
            return 0.28;
        }

        if (MediumCharacters.Contains(character, StringComparison.Ordinal))
        {
            return 0.36;
        }

        if (character is 'm' or 'w')
        {
            return 0.86;
        }

        if (WideCharacters.Contains(character, StringComparison.Ordinal))
        {
            return 0.96;
        }

        if (char.IsAsciiLetterUpper(character))
        {
            return 0.74;
        }

        return char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) ? 0.58 : 1.0;
    }
}
