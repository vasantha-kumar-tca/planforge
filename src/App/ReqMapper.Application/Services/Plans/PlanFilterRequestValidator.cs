using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Plans;

/// <summary>
/// Checks the query values of a plan view and turns them into a <see cref="PlanBreakdownFilter"/>: text and layer
/// are trimmed and a blank one means "not set"; the status is read ignoring case. An unknown layer or assignee is
/// not an error, it matches nothing. Shared by the three handlers that take a filter.
/// </summary>
public static class PlanFilterRequestValidator
{
    public const int MaxTextLength = 100;

    public static Result<PlanBreakdownFilter> Validate(PlanFilterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        List<ResultError> errors = [];

        string? text = NullIfBlank(request.Q);
        if (text is { Length: > MaxTextLength })
        {
            errors.Add(PlanVersionErrors.FilterTextTooLong(MaxTextLength));
        }

        string? status = NullIfBlank(request.Status);
        PlanTaskStatus? parsed = status is null ? null : ParseStatus(status);
        if (status is not null && parsed is null)
        {
            errors.Add(PlanVersionErrors.UnknownTaskStatus(status));
        }

        return errors.Count > 0
            ? Result.Failure<PlanBreakdownFilter>(errors)
            : Result.Success(new PlanBreakdownFilter(text, request.Assignee, NullIfBlank(request.Layer), parsed));
    }

    // By name only: Enum.TryParse would also take a number such as "1".
    private static PlanTaskStatus? ParseStatus(string value) =>
        Enum.GetValues<PlanTaskStatus>().Cast<PlanTaskStatus?>()
            .FirstOrDefault(status => string.Equals(status.ToString(), value, StringComparison.OrdinalIgnoreCase));

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
