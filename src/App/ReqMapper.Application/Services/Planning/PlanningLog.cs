using Microsoft.Extensions.Logging;

namespace ReqMapper.Application.Services.Planning;

/// <summary>Log lines of the planning use cases: operator detail that the stored failure message leaves out.</summary>
internal static partial class PlanningLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Error,
        Message = "Planning run {RunId} failed unexpectedly.")]
    public static partial void UnexpectedFailure(ILogger logger, Exception exception, Guid runId);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning,
        Message = "Planning run {RunId} stopped with {FailureCode}.")]
    public static partial void RunFailed(ILogger logger, Guid runId, string failureCode);

    // The failure message can carry verifier text, so it stays at Debug and out of exported logs.
    [LoggerMessage(EventId = 5, Level = LogLevel.Debug,
        Message = "Planning run {RunId} failure message: {FailureMessage}")]
    public static partial void RunFailedMessage(ILogger logger, Guid runId, string failureMessage);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning,
        Message = "Planning run {RunId} could not save its plan as version {Number}: another version took that number.")]
    public static partial void PlanNumberTaken(ILogger logger, Guid runId, int number);

    [LoggerMessage(EventId = 4, Level = LogLevel.Warning,
        Message = "Planning run {RunId} saved its plan without a risk review: {Outcome}.")]
    public static partial void RiskReviewSkipped(ILogger logger, Guid runId, string outcome);
}
