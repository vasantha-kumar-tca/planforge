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

    public static ResultError RunNotFound { get; } = new(
        "Planning.RunNotFound", "This planning run no longer exists.", ErrorType.NotFound);

    public static ResultError NoReadyDocuments { get; } = new(
        "Planning.NoReadyDocuments",
        "This project has no document that is ready. Upload a requirements document and wait until it is ready.",
        ErrorType.Unprocessable);

    public static ResultError RunAlreadyActive { get; } = new(
        "Planning.RunAlreadyActive",
        "Planning is already running for this project. Wait until it finishes.",
        ErrorType.Conflict);

    public static ResultError RunNotCompleted { get; } = new(
        "Planning.RunNotCompleted",
        "This planning run has not completed, so it has no evidence to show.",
        ErrorType.Conflict);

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
