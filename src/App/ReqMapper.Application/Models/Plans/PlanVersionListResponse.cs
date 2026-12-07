namespace ReqMapper.Application.Models.Plans;

/// <summary>The versions of a project's plan, newest first. Empty when the project has no plan yet.</summary>
public sealed record PlanVersionListResponse(IReadOnlyList<PlanVersionSummaryResponse> Versions);
