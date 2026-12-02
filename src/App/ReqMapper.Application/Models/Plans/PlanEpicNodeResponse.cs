namespace ReqMapper.Application.Models.Plans;

/// <summary>An epic in the plan tree, with its roll-up, its people and its stories in scope.</summary>
public sealed record PlanEpicNodeResponse(
    string EpicId,
    string Title,
    string? Description,
    bool IsContext,
    PlanRollupResponse Rollup,
    IReadOnlyList<NodePersonResponse> People,
    IReadOnlyList<PlanStoryNodeResponse> Stories);
