namespace PlanForge.Agents.Agents;

/// <summary>
/// The bounds C# puts on the draft text an agent streams. Anything beyond a bound is dropped, never sent, so a
/// misbehaving model cannot flood the host or the screen.
/// </summary>
internal static class AgentTextLimits
{
    /// <summary>The most lines one attempt may stream. Later lines are dropped.</summary>
    public const int MaxLinesPerAttempt = 200;

    /// <summary>The most characters one line may hold. The rest of the value is dropped.</summary>
    public const int MaxCharactersPerLine = 400;

    /// <summary>How deep the answer's JSON may nest before the scanner stops looking for text.</summary>
    public const int MaxNestingDepth = 16;

    /// <summary>The longest property name the scanner keeps. A longer one never matches a watched field.</summary>
    public const int MaxPropertyNameCharacters = 64;
}
