namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// Makes a new current version with the content of an earlier one. <paramref name="CurrentVersionId"/> is the version the
/// user sees as current; the restore fails when it is not the latest any more. The filter shapes the answer only.
/// </summary>
public sealed record RestorePlanVersionCommand(Guid ProjectId, Guid VersionId, Guid CurrentVersionId, PlanFilterRequest Filter);
