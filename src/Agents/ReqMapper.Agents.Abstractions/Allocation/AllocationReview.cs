namespace ReqMapper.Agents.Abstractions.Allocation;

/// <summary>A verified review of one allocation.</summary>
/// <param name="Explanations">Why tasks went to whom, or stayed unassigned. Only explanations that match the allocation.</param>
/// <param name="Accepted">Suggestions C# proved fit capacity and skills.</param>
/// <param name="Rejected">Suggestions C# refused, each with its reason.</param>
public sealed record AllocationReview(
    IReadOnlyList<AllocationExplanation> Explanations,
    IReadOnlyList<AcceptedSuggestion> Accepted,
    IReadOnlyList<RejectedSuggestion> Rejected);
