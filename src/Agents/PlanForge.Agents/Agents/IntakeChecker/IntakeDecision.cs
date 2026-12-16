using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>What C# decides after the Intake Checker's verdict.</summary>
internal abstract record IntakeDecision
{
    /// <summary>The documents describe one product to build and do not contradict each other: planning goes on.</summary>
    public sealed record Proceed : IntakeDecision;

    /// <summary>The documents cannot be planned as they are: the run stops with these texts.</summary>
    /// <param name="Reason">Why the run stops.</param>
    /// <param name="Summary">At most <see cref="IntakeLimits.MaxSummaryCharacters"/> characters.</param>
    /// <param name="Questions">Between <see cref="IntakeLimits.MinQuestions"/> and <see cref="IntakeLimits.MaxQuestions"/> distinct questions.</param>
    public sealed record Clarify(ClarificationReason Reason, string Summary, IReadOnlyList<string> Questions) : IntakeDecision;
}
