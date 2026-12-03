namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// Applies one of the matcher's checked suggestions (<c>SG1</c>) of a plan version, which makes a new version. The
/// filter shapes the answer only.
/// </summary>
public sealed record ApplyAllocationSuggestionCommand(Guid ProjectId, Guid VersionId, string? SuggestionId, PlanFilterRequest Filter);
