namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The approval of the blueprint by the user, with any swaps. Approval is the only decision in this version.</summary>
/// <param name="Swaps">The choices the user replaced; empty when the user approves as proposed.</param>
public sealed record BlueprintDecision(IReadOnlyList<ChoiceSwap> Swaps);
