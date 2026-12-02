namespace ReqMapper.Application.Models.Plans;

/// <summary>The member who owns a story and the hours that member has in it. The name is null when deleted since.</summary>
public sealed record StoryOwnerResponse(Guid MemberId, string? MemberName, decimal StoryHours);
