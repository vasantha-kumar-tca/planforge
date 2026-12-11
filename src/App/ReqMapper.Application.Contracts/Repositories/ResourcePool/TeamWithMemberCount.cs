using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Contracts.Repositories.ResourcePool;

/// <summary>A team and how many members it has now.</summary>
public sealed record TeamWithMemberCount(Team Team, int MemberCount);
