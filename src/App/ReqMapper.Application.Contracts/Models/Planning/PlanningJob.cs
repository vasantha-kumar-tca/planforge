using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Domain.Ownership;
using PlanningRunId = ReqMapper.Domain.Planning.PlanningRunId;

namespace ReqMapper.Application.Contracts.Models.Planning;

/// <summary>
/// One queued unit of work: run this planning run, as this owner, from the start, from its checkpoint, with the
/// user's blueprint decision, or as a retry. <paramref name="Decision"/> is set for
/// <see cref="PlanningJobKind.BlueprintDecision"/> only. It lives in memory: a restart sees the pending review
/// again and the user decides again.
/// </summary>
public sealed record PlanningJob(PlanningRunId RunId, UserId OwnerId, PlanningJobKind Kind, BlueprintDecision? Decision = null);
