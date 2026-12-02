namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// One version of a project's plan: its tasks, who works on them, and how loaded each member is. Version 1 comes
/// from the planning run; every later version is one estimate edit of the version before it, so the based-on
/// fields and the estimate change are null for version 1.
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
    PlanTotalsResponse Totals);
