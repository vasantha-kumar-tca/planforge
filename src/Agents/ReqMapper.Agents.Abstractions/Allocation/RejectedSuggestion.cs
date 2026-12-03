namespace ReqMapper.Agents.Abstractions.Allocation;

/// <summary>A suggestion C# refused.</summary>
/// <param name="Change">What the model suggested.</param>
/// <param name="Reason">Why C# refused it.</param>
/// <param name="AffectedTaskId">The task that failed the check (unknown, unqualified member, over hours, user-pinned) or that would be left unassigned. <see langword="null"/> for <see cref="RejectionReason.NoChange"/>.</param>
public sealed record RejectedSuggestion(SuggestedChange Change, RejectionReason Reason, string? AffectedTaskId);
