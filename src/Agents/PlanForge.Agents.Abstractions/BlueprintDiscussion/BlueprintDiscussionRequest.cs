using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Abstractions.BlueprintDiscussion;

/// <summary>One turn of the blueprint discussion. Every text in it is untrusted data.</summary>
/// <param name="Choices">Every layer of the proposed blueprint, in blueprint order.</param>
/// <param name="EarlierTurns">The turns before this one, oldest first.</param>
/// <param name="Message">What the reviewer wrote this turn.</param>
/// <param name="Scope">The pool scope of the run the plan came from, or <see langword="null"/> for the whole pool.</param>
public sealed record BlueprintDiscussionRequest(
    IReadOnlyList<DiscussedChoice> Choices,
    IReadOnlyList<BlueprintDiscussionTurn> EarlierTurns,
    string Message,
    PlanningPoolScope? Scope = null);
