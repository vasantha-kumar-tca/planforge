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

    /// <summary>The input is bigger than the allowed size; the Api answers 413 (ADR 0021).</summary>
    TooLarge,

    /// <summary>The request is well formed but contradicts stored data (for example an unknown layer); the Api answers 400 with the error code.</summary>
    BadRequest,

    /// <summary>The request is well formed but the current state cannot act on it; the Api answers 422.</summary>
    Unprocessable,
}
