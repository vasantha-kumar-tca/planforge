namespace ReqMapper.Application.Models.ResourcePool;

/// <summary>A team as the client sees it, with how many members it has now.</summary>
public sealed record TeamResponse(Guid Id, string Name, int MemberCount);
