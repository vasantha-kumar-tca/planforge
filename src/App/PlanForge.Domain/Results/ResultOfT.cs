namespace PlanForge.Domain.Results;

/// <summary>
/// The outcome of an operation that returns a value: the value, or a non-empty list of errors.
/// Create one with <see cref="Result.Success{T}(T)"/> or <see cref="Result.Failure{T}(ResultError)"/>.
/// </summary>
/// <typeparam name="T">The type of the value on success.</typeparam>
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T? value, IReadOnlyList<ResultError> errors)
    {
        _value = value;
        Errors = errors;
    }

    public bool IsSuccess => Errors.Count == 0;

    public bool IsFailure => !IsSuccess;

    /// <summary>Empty on success, never empty on failure.</summary>
    public IReadOnlyList<ResultError> Errors { get; }

    /// <summary>The value. Reading it from a failure is a programmer error and throws.</summary>
    public T Value => _value is not null && IsSuccess
        ? _value
        : throw new InvalidOperationException("A failed result has no value. Check IsSuccess first.");

    internal static Result<T> FromValue(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Result<T>(value, []);
    }

    internal static Result<T> FromErrors(IReadOnlyList<ResultError> errors) => new(default, errors);
}
