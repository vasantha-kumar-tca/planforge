namespace ReqMapper.Domain.Results;

/// <summary>The kind of failure, so the Api can choose an HTTP status without knowing the rule.</summary>
public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
    Failure,

    /// <summary>A dependency the caller cannot fix is not available right now (ADR 0023).</summary>
    Unavailable,
}
