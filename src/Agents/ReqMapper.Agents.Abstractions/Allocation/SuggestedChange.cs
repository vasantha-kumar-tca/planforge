namespace ReqMapper.Agents.Abstractions.Allocation;

/// <summary>A change the model proposes: give some whole tasks to named members.</summary>
/// <param name="Pins">The pins to add to the allocation, at most three.</param>
/// <param name="Reason">Why the change helps, written by the model and capped in length.</param>
public sealed record SuggestedChange(IReadOnlyList<TaskPin> Pins, string Reason);
