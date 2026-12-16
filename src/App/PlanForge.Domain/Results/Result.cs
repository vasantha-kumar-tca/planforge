namespace PlanForge.Domain.Results;

/// <summary>
/// The outcome of an operation that returns no value: success, or a non-empty list of errors.
/// Use <see cref="Result{T}"/> when the operation also returns a value.
/// </summary>
public sealed class Result
{
    private static readonly Result _success = new([]);

    private Result(IReadOnlyList<ResultError> errors) => Errors = errors;

    public bool IsSuccess => Errors.Count == 0;

    public bool IsFailure => !IsSuccess;

    /// <summary>Empty on success, never empty on failure.</summary>
    public IReadOnlyList<ResultError> Errors { get; }

    public static Result Success() => _success;

    public static Result Failure(ResultError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result([error]);
    }

    public static Result Failure(IReadOnlyList<ResultError> errors) => new(RequireErrors(errors));

    public static Result<T> Success<T>(T value) => Result<T>.FromValue(value);

    public static Result<T> Failure<T>(ResultError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return Result<T>.FromErrors([error]);
    }

    public static Result<T> Failure<T>(IReadOnlyList<ResultError> errors) => Result<T>.FromErrors(RequireErrors(errors));

    private static IReadOnlyList<ResultError> RequireErrors(IReadOnlyList<ResultError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count == 0)
        {
            throw new ArgumentException("A failure needs at least one error.", nameof(errors));
        }

        return errors;
    }
}
