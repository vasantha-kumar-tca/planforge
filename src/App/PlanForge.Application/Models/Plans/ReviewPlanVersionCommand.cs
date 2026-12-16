namespace PlanForge.Application.Models.Plans;

/// <summary>Asks for the matcher's commentary on one plan version, writing it first if the version has none.</summary>
public sealed record ReviewPlanVersionCommand(Guid ProjectId, Guid VersionId);
