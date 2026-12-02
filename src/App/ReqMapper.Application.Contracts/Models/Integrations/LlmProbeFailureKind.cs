namespace ReqMapper.Application.Contracts.Models.Integrations;

/// <summary>Why an endpoint did not answer the probe.</summary>
public enum LlmProbeFailureKind
{
    Timeout,
    ConnectionFailed,
    Unauthorized,
    HttpError,
    Unexpected,
}
