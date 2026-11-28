namespace ReqMapper.Domain.Results;

/// <summary>The kind of failure, so the Api can choose an HTTP status without knowing the rule.</summary>
public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
    Failure,
}
