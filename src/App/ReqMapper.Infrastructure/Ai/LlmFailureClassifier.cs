using System.ClientModel;
using System.Net;
using ReqMapper.Application.Contracts.Models.Integrations;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>Turns an exception from the OpenAI SDK or its transport into an <see cref="LlmFailure"/>. Used by the fallback client and the probe.</summary>
internal static class LlmFailureClassifier
{
    /// <summary>
    /// Returns <see langword="null"/> when the caller cancelled: that is never a failure of the endpoint
    /// and must propagate.
    /// </summary>
    public static LlmFailure? Classify(Exception exception, CancellationToken callerToken)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (callerToken.IsCancellationRequested)
        {
            return null;
        }

        return exception switch
        {
            // The SDK's NetworkTimeout (or the probe's deadline) fired while the caller is still waiting.
            OperationCanceledException or TimeoutException => new LlmFailure(LlmProbeFailureKind.Timeout, null),
            AggregateException aggregate => ClassifyLastAttempt(aggregate, callerToken),
            ClientResultException { Status: 0 } failed => ClassifyWithoutResponse(failed),
            ClientResultException failed => ClassifyStatus(failed.Status),
            HttpRequestException => new LlmFailure(LlmProbeFailureKind.ConnectionFailed, null),
            _ => new LlmFailure(LlmProbeFailureKind.Unexpected, null),
        };
    }

    // The SDK's retry policy throws an AggregateException of every attempt's exception once its retries are
    // used up (the SDK offers no switch for that). The last attempt is the endpoint's current state, so it decides.
    private static LlmFailure? ClassifyLastAttempt(AggregateException aggregate, CancellationToken callerToken) =>
        aggregate.Flatten().InnerExceptions.LastOrDefault() is { } lastAttempt
            ? Classify(lastAttempt, callerToken)
            : new LlmFailure(LlmProbeFailureKind.Unexpected, null);

    // Status 0: the SDK wraps a transport error, so the cause is the inner exception.
    private static LlmFailure ClassifyWithoutResponse(ClientResultException failed) => failed.InnerException switch
    {
        OperationCanceledException or TimeoutException => new LlmFailure(LlmProbeFailureKind.Timeout, null),
        HttpRequestException or IOException => new LlmFailure(LlmProbeFailureKind.ConnectionFailed, null),
        _ => new LlmFailure(LlmProbeFailureKind.Unexpected, null),
    };

    private static LlmFailure ClassifyStatus(int status) => status is (int)HttpStatusCode.Unauthorized or (int)HttpStatusCode.Forbidden
        ? new LlmFailure(LlmProbeFailureKind.Unauthorized, status)
        : new LlmFailure(LlmProbeFailureKind.HttpError, status);
}
