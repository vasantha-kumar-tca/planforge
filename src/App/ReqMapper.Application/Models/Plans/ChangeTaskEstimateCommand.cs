namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// Sets one task's estimated hours in a plan version, which makes a new version. The filter shapes the answer
/// only: the new version is shown through it.
/// </summary>
public sealed record ChangeTaskEstimateCommand(Guid ProjectId, Guid VersionId, string? TaskId, decimal EstimatedHours, PlanFilterRequest Filter);
