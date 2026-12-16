using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Models.Plans;

/// <summary>
/// One version of a project's plan: its tasks, who works on them, how loaded each member is, and the tree of epics
/// and stories with roll-ups (<paramref name="Epics"/>). Version 1 comes
/// from the planning run; every later version is one estimate edit, pin change or applied suggestion of the version before it, so the
/// based-on fields, the estimate change and the pin changes are null for version 1 (an edit has one kind of change only). <paramref name="IsCurrent"/> is true for the project's latest version, and <paramref name="Origin"/> says what made the version; a restored version has <paramref name="RestoredFromVersionNumber"/>. <paramref name="Tasks"/>, <paramref name="Members"/>,
/// <paramref name="Totals"/> and <paramref name="FilterOptions"/> cover the whole plan; <paramref name="Epics"/> and
/// <paramref name="Charts"/> cover the tasks in scope of <paramref name="Filter"/>.
/// <paramref name="Commentary"/> and <paramref name="Risks"/> cover the whole plan and are never filtered. <paramref name="Placeholders"/> are the people a What-If change added to this plan.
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
    IReadOnlyList<PinChangeResponse>? PinChanges,
    string? AppliedSuggestionId,
    bool IsCurrent,
    PlanVersionOrigin Origin,
    int? RestoredFromVersionNumber,
    AllocationPolicyResponse Policy,
    IReadOnlyList<PlanTaskResponse> Tasks,
    IReadOnlyList<MemberUtilisationResponse> Members,
    PlanTotalsResponse Totals,
    IReadOnlyList<PlanEpicNodeResponse> Epics,
    PlanFilterResponse Filter,
    PlanFilterOptionsResponse FilterOptions,
    PlanChartsResponse Charts,
    PlanCommentaryResponse Commentary,
    PlanRisksResponse Risks,
    IReadOnlyList<PlanPlaceholderResponse> Placeholders,
    PlanningScopeResponse Scope);
