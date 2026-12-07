namespace ReqMapper.Application.Models.Plans;

/// <summary>Asks for the gaps and risks of one plan version, writing the reviewer's explanations first if the version has none.</summary>
public sealed record ReviewPlanRisksCommand(Guid ProjectId, Guid VersionId);
