using Microsoft.Extensions.Logging;
using ReqMapper.Application.Integrations;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// Every log line of the LLM provider. Parameters are names, models, counts and failure kinds only:
/// never a key, a prompt or a response body.
/// </summary>
internal static partial class LlmLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "LLM endpoints are not configured; set Llm:Endpoints and Llm:Default (see README).")]
    public static partial void NotConfigured(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information,
        Message = "LLM endpoint {EndpointName} is reachable ({DurationMilliseconds} ms).")]
    public static partial void EndpointReachable(ILogger logger, string endpointName, long durationMilliseconds);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning,
        Message = "LLM endpoint {EndpointName} is not reachable: {FailureKind} (HTTP status {HttpStatusCode}).")]
    public static partial void EndpointUnreachable(ILogger logger, string endpointName, LlmProbeFailureKind failureKind, int? httpStatusCode);

    [LoggerMessage(EventId = 4, Level = LogLevel.Information,
        Message = "Agent {AgentName} skips endpoint {EndpointName} (model {Model}): the request uses tools and the endpoint has ToolCalling: false.")]
    public static partial void EndpointSkipped(ILogger logger, string agentName, string endpointName, string model);

    [LoggerMessage(EventId = 5, Level = LogLevel.Warning,
        Message = "Agent {AgentName}: endpoint {EndpointName} (model {Model}) failed with {FailureKind} (HTTP status {HttpStatusCode}) on attempt {Attempt}; trying the next endpoint.")]
    public static partial void EndpointFailedTransiently(
        ILogger logger, string agentName, string endpointName, string model, LlmProbeFailureKind failureKind, int? httpStatusCode, int attempt);

    [LoggerMessage(EventId = 6, Level = LogLevel.Warning,
        Message = "Agent {AgentName}: endpoint {EndpointName} (model {Model}) returned blank content on attempt {Attempt} of {MaxAttempts}.")]
    public static partial void BlankContent(ILogger logger, string agentName, string endpointName, string model, int attempt, int maxAttempts);

    [LoggerMessage(EventId = 7, Level = LogLevel.Debug,
        Message = "Agent {AgentName}: endpoint {EndpointName} (model {Model}) answered on attempt {Attempt}.")]
    public static partial void EndpointAnswered(ILogger logger, string agentName, string endpointName, string model, int attempt);
}
