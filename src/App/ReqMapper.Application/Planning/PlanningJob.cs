using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Planning;

/// <summary>One queued unit of work: run this planning run, as this owner, from the start or from its checkpoint.</summary>
public sealed record PlanningJob(PlanningRunId RunId, UserId OwnerId, PlanningJobKind Kind);
