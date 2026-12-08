using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.Http;

/// <summary>Turns the errors of a failed <see cref="Result"/> into an RFC 7807 response.</summary>
internal static class ResultHttpMapping
{
    private const string CodeExtension = "code";
    private const string RejectedExtension = "rejected";

    /// <summary>
    /// The first error decides the status. Validation errors become a validation problem whose
    /// <c>errors</c> keys are the error targets in camelCase (<c>Skills[1].Name</c> becomes <c>skills[1].name</c>).
    /// Other errors become a problem whose detail is the error message and whose top-level <c>code</c>
    /// property is the error code, so a client can tell two failures with the same status apart.
    /// </summary>
    public static ProblemHttpResult ToProblem(this IReadOnlyList<ResultError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count == 0)
        {
            throw new ArgumentException("A problem needs at least one error.", nameof(errors));
        }

        ResultError first = errors[0];
        return first.Type == ErrorType.Validation
            ? TypedResults.Problem(new HttpValidationProblemDetails(ToValidationErrors(errors)))
            : TypedResults.Problem(ToProblemDetails(first));
    }

    /// <summary>A problem for one error that also carries the items that caused it, in a top-level <c>rejected</c> property.</summary>
    public static ProblemHttpResult ToProblem<T>(this ResultError error, IReadOnlyList<T> rejected)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(rejected);

        ProblemDetails details = ToProblemDetails(error);
        details.Extensions[RejectedExtension] = rejected;

        return TypedResults.Problem(details);
    }

    private static ProblemDetails ToProblemDetails(ResultError error) => new()
    {
        Status = StatusCodeFor(error.Type),
        Detail = error.Message,
        Extensions = { [CodeExtension] = error.Code },
    };

    private static int StatusCodeFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.BadRequest => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.TooLarge => StatusCodes.Status413PayloadTooLarge,
        ErrorType.Unprocessable => StatusCodes.Status422UnprocessableEntity,
        ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };

    private static Dictionary<string, string[]> ToValidationErrors(IReadOnlyList<ResultError> errors) =>
        errors
            .GroupBy(error => ToCamelCasePath(error.Target))
            .ToDictionary(group => group.Key, group => group.Select(error => error.Message).ToArray());

    private static string ToCamelCasePath(string? target) =>
        target is null ? string.Empty : string.Join('.', target.Split('.').Select(ToCamelCaseSegment));

    // A segment is a property name with an optional index, such as "Skills[1]"; only the name is converted.
    private static string ToCamelCaseSegment(string segment)
    {
        int indexStart = segment.IndexOf('[', StringComparison.Ordinal);
        return indexStart < 0
            ? JsonNamingPolicy.CamelCase.ConvertName(segment)
            : JsonNamingPolicy.CamelCase.ConvertName(segment[..indexStart]) + segment[indexStart..];
    }
}
