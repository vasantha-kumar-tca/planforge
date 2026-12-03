namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// A suggestion the check refused. <paramref name="RejectionReason"/> is the name of the reason; the task that
/// failed it, when there is one, is <paramref name="AffectedTaskId"/>.
/// </summary>
public sealed record RejectedSuggestionResponse(
    string Reason,
    string RejectionReason,
    string? AffectedTaskId,
    IReadOnlyList<SuggestedPinResponse> Pins);
