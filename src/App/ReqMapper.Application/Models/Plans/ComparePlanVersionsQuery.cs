namespace ReqMapper.Application.Models.Plans;

/// <summary>Asks what changed from version <paramref name="FromVersionId"/> to version <paramref name="ToVersionId"/>.</summary>
public sealed record ComparePlanVersionsQuery(Guid ProjectId, Guid FromVersionId, Guid ToVersionId);
