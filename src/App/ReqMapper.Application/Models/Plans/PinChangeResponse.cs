namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// One pin that changed in a plan version. A missing from-member means the task was not pinned before, a missing
/// to-member means it was unpinned. A name is null when that member was deleted since.
/// </summary>
public sealed record PinChangeResponse(
    string TaskId, Guid? FromMemberId, string? FromMemberName, Guid? ToMemberId, string? ToMemberName);
