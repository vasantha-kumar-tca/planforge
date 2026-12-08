using Microsoft.Extensions.Logging;

namespace ReqMapper.Application.Services.Plans;

/// <summary>Log lines of the plan version use cases.</summary>
internal static partial class PlanVersionLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "The risk review of plan version {VersionId} ran without its external tools: a configured source was unavailable.")]
    public static partial void RiskReviewWithoutExternalTools(ILogger logger, Guid versionId);
}
