namespace ReqMapper.Application.Models.ResourcePool;

/// <summary>Which member to replace (from the route) and with what (from the body).</summary>
public sealed record UpdateTeamMemberCommand(Guid MemberId, UpdateTeamMemberRequest Request);
