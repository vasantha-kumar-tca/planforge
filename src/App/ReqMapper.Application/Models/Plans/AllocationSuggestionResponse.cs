namespace ReqMapper.Application.Models.Plans;

/// <summary>A suggestion the allocator has proven to fit capacity and skills. It can be applied by its ID.</summary>
public sealed record AllocationSuggestionResponse(
    string SuggestionId,
    string Reason,
    IReadOnlyList<SuggestedPinResponse> Pins,
    IReadOnlyList<MemberHoursChangeResponse> HoursChanges,
    IReadOnlyList<string> NewlyAssignedTaskIds,
    IReadOnlyList<MovedTaskResponse> MovedTasks);
