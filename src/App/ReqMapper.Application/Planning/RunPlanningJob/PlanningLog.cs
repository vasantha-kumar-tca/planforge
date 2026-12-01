using Microsoft.Extensions.Logging;

namespace ReqMapper.Application.Planning.RunPlanningJob;

/// <summary>Log lines of the planning use cases: operator detail that the stored failure message leaves out.</summary>
internal static partial class PlanningLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Error,
        Message = "Planning run {RunId} failed unexpectedly.")]
    public static partial void UnexpectedFailure(ILogger logger, Exception exception, Guid runId);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning,
        Message = "Planning run {RunId} stopped with {FailureCode}: {FailureMessage}")]
    public static partial void RunFailed(ILogger logger, Guid runId, string failureCode, string failureMessage);
}
