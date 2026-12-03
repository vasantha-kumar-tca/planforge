namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// A pool member's load: the hours assigned on the tasks in scope against all the hours the member has. The
/// percentage is null when the member has no available hours. The name is null when the member was deleted since.
/// </summary>
public sealed record PersonLoadResponse(
    Guid MemberId,
    string? MemberName,
    decimal AssignedHours,
    decimal AvailableHours,
    decimal? UtilisationPercent);
