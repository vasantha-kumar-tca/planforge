namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>What C# decides after the Intake Checker's verdict.</summary>
internal abstract record IntakeDecision
{
    /// <summary>The documents describe something to build: planning goes on.</summary>
    public sealed record Proceed : IntakeDecision;

    /// <summary>The documents describe nothing to build: the run stops with these cleaned texts.</summary>
    /// <param name="Summary">At most <see cref="IntakeLimits.MaxSummaryCharacters"/> characters.</param>
    /// <param name="Questions">Between <see cref="IntakeLimits.MinQuestions"/> and <see cref="IntakeLimits.MaxQuestions"/> distinct questions.</param>
    public sealed record Clarify(string Summary, IReadOnlyList<string> Questions) : IntakeDecision;
}
