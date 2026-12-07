namespace ReqMapper.Application.Models.Plans;

/// <summary>The person an Upskill recommendation names, with what C# knows about them. <paramref name="MemberName"/> is null for a former member.</summary>
public sealed record NearestMemberResponse(Guid MemberId, string? MemberName, int CurrentProficiency, decimal FreeHours);
