using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Models.Plans;

/// <summary>A line of draft text written while the commentary on a plan version is reviewed. It is never stored.</summary>
public sealed record CommentaryText(PlanVersionId VersionId, AgentTextResponse Text);
