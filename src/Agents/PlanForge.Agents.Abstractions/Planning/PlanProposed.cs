namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>The workflow produced a plan. It is the last update of a successful stream.</summary>
/// <param name="Proposal">The plan.</param>
public sealed record PlanProposed(PlanProposal Proposal) : PlanningUpdate;
