using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Application.Contracts.Models.Planning;

/// <param name="RunId">The run to work on.</param>
/// <param name="Kind">How the job begins.</param>
/// <param name="Decision">The user's decision; required for <see cref="PlanningJobKind.BlueprintDecision"/>, unused otherwise.</param>
public sealed record RunPlanningJobCommand(Guid RunId, PlanningJobKind Kind, BlueprintDecision? Decision = null);
