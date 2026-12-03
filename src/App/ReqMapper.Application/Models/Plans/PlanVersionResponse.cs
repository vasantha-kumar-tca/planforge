namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// One version of a project's plan: its tasks, who works on them, how loaded each member is, and the tree of epics
/// and stories with roll-ups (<paramref name="Epics"/>). Version 1 comes
/// from the planning run; every later version is one estimate edit of the version before it, so the based-on
/// fields and the estimate change are null for version 1. <paramref name="Tasks"/>, <paramref name="Members"/>,
/// <paramref name="Totals"/> and <paramref name="FilterOptions"/> cover the whole plan; <paramref name="Epics"/> and
/// <paramref name="Charts"/> cover the tasks in scope of <paramref name="Filter"/>.
/// </summary>
public sealed record PlanVersionResponse(
    Guid VersionId,
    int Number,
    Guid RunId,
    DateTimeOffset CreatedAt,
    int ProjectWeeks,
    Guid? BasedOnVersionId,
    int? BasedOnVersionNumber,
    EstimateChangeResponse? EstimateChange,
    AllocationPolicyResponse Policy,
    IReadOnlyList<PlanTaskResponse> Tasks,
    IReadOnlyList<MemberUtilisationResponse> Members,
    PlanTotalsResponse Totals,
    IReadOnlyList<PlanEpicNodeResponse> Epics,
    PlanFilterResponse Filter,
    PlanFilterOptionsResponse FilterOptions,
    PlanChartsResponse Charts);
