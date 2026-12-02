namespace ReqMapper.Application.Plans.ChangeTaskEstimate;

/// <summary>Sets one task's estimated hours in a plan version, which makes a new version.</summary>
public sealed record ChangeTaskEstimateCommand(Guid ProjectId, Guid VersionId, string? TaskId, decimal EstimatedHours);
