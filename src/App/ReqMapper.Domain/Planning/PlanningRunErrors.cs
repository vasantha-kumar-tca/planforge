using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Planning;

/// <summary>
/// Every named failure of planning runs. Some are returned to the caller (not found, conflicts);
/// <see cref="ResumeLimitReached"/> is stored on the run as its <see cref="PlanningFailure"/>.
/// </summary>
public static class PlanningRunErrors
{
    /// <summary>The code stored on a run that was resumed too often. Plain, like the library's failure codes.</summary>
    public const string ResumeLimitReachedCode = "ResumeLimitReached";

    /// <summary>The code of a failure that the user cannot retry. Plain, like the library's failure codes.</summary>
    public const string CheckpointNotResumableCode = "CheckpointNotResumable";

    /// <summary>The code the agents library gives a decision that cannot be applied to the blueprint. Plain, like the library's failure codes.</summary>
    public const string BlueprintInvalidCode = "BlueprintInvalid";

    public static ResultError RunNotFound { get; } = new(
        "Planning.RunNotFound", "This planning run no longer exists.", ErrorType.NotFound);

    public static ResultError NoReadyDocuments { get; } = new(
        "Planning.NoReadyDocuments",
        "This project has no document that is ready. Upload a requirements document and wait until it is ready.",
        ErrorType.Unprocessable);

    /// <summary>The picked team (or teams, when none of them has a member) cannot be planned for.</summary>
    public static ResultError ScopeHasNoMembers(IReadOnlyList<string> teamNames) => new(
        "Planning.ScopeHasNoMembers",
        teamNames.Count == 1
            ? $"The team '{teamNames[0]}' has no members. Add members to it or pick another scope."
            : $"These teams have no members: {string.Join(", ", teamNames.Select(name => $"'{name}'"))}. Add members to them or pick another scope.",
        ErrorType.Unprocessable);

    public static ResultError ScopeModeInvalid { get; } = new(
        "Planning.ScopeModeInvalid",
        "Pick a planning scope: the entire pool, selected teams or best technology.",
        ErrorType.Validation,
        "Mode");

    public static ResultError ScopeNeedsTeams { get; } = new(
        "Planning.ScopeNeedsTeams",
        "Pick at least one team to plan for.",
        ErrorType.Validation,
        "TeamIds");

    public static ResultError ScopeTeamsNotAllowed { get; } = new(
        "Planning.ScopeTeamsNotAllowed",
        "Teams can only be picked when the scope is selected teams.",
        ErrorType.Validation,
        "TeamIds");

    public static ResultError ScopeTooManyTeams { get; } = new(
        "Planning.ScopeTooManyTeams",
        $"Pick at most {ResourcePoolLimits.MaxTeamsPerPlanningRun} teams to plan for.",
        ErrorType.Validation,
        "TeamIds");

    public static ResultError ScopeTeamNotFound(Guid teamId) => new(
        "Planning.ScopeTeamNotFound",
        $"The team {teamId} does not exist.",
        ErrorType.Validation,
        "TeamIds");

    public static ResultError RunAlreadyActive { get; } = new(
        "Planning.RunAlreadyActive",
        "Planning is already running for this project. Wait until it finishes.",
        ErrorType.Conflict);

    public static ResultError NoEvidenceYet { get; } = new(
        "Planning.NoEvidenceYet",
        "This planning run has not analysed the documents yet, so it has no evidence to show.",
        ErrorType.Conflict);

    public static ResultError NoRunYet { get; } = new(
        "Planning.NoRunYet", "This project has not been planned yet.", ErrorType.NotFound);

    public static ResultError NoBlueprintYet { get; } = new(
        "Planning.NoBlueprintYet",
        "This planning run has not proposed a blueprint yet.",
        ErrorType.Conflict);

    public static ResultError RunNotAwaitingReview { get; } = new(
        "Planning.RunNotAwaitingReview",
        "This planning run is not waiting for a blueprint decision.",
        ErrorType.Conflict);

    public static ResultError RunNotFailed { get; } = new(
        "Planning.RunNotFailed", "Only a failed planning run can be retried.", ErrorType.Conflict);

    public static ResultError RunNotResumable { get; } = new(
        "Planning.RunNotResumable",
        "This run cannot be resumed. Start a new run.",
        ErrorType.Conflict);

    public static ResultError ClarificationInvalid { get; } = new(
        "Planning.ClarificationInvalid",
        $"A clarification needs a summary of up to {PlanningRunLimits.MaxClarificationSummaryLength} characters and {PlanningRunLimits.MinClarificationQuestions} to {PlanningRunLimits.MaxClarificationQuestions} questions of up to {PlanningRunLimits.MaxClarificationQuestionLength} characters.",
        ErrorType.Unprocessable);

    public static ResultError MandatedSwapNotConfirmed(string layer) => new(
        "Planning.MandatedSwapNotConfirmed",
        $"The technology for layer '{layer}' is mandated by the documents. Confirm the swap to replace it.",
        ErrorType.BadRequest);

    public static ResultError UnknownBlueprintLayer(string layer) => new(
        "Planning.UnknownBlueprintLayer",
        $"The blueprint has no layer '{layer}'.",
        ErrorType.BadRequest);

    public static ResultError SwapTechnologyInvalid(int index) => new(
        "Planning.SwapTechnologyInvalid",
        $"Enter a technology of 1 to {PlanningRunLimits.MaxSwapTextLength} characters.",
        ErrorType.Validation,
        $"Swaps[{index}].Technology");

    public static ResultError SwapSkillNameInvalid(int index) => new(
        "Planning.SwapSkillNameInvalid",
        $"Enter a skill name of 1 to {PlanningRunLimits.MaxSwapTextLength} characters.",
        ErrorType.Validation,
        $"Swaps[{index}].SkillName");

    public static ResultError SwapLayerInvalid(int index) => new(
        "Planning.SwapLayerInvalid",
        "Name the layer to change, once per layer.",
        ErrorType.Validation,
        $"Swaps[{index}].Layer");

    public static ResultError ProjectHasActiveRun { get; } = new(
        "Planning.ProjectHasActiveRun",
        "Planning is running for this project. Delete it after the run finishes.",
        ErrorType.Conflict);

    public static ResultError DocumentInActiveRun { get; } = new(
        "Planning.DocumentInActiveRun",
        "Planning is running for this project and reads its documents. Delete the document after the run finishes.",
        ErrorType.Conflict);

    public static ResultError ResumeLimitReached(int attempts) => new(
        ResumeLimitReachedCode,
        $"Planning was interrupted {attempts} times. Start a new run.",
        ErrorType.Failure);

    /// <summary>A status change the status machine does not allow.</summary>
    public static ResultError InvalidStatusChange(PlanningRunStatus from, PlanningRunStatus to) => new(
        "Planning.InvalidStatusChange",
        $"A planning run that is {from} cannot become {to}.",
        ErrorType.Conflict);
}
