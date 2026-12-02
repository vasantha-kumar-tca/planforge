using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Plans.ChangeTaskEstimate;

/// <summary>
/// Checks the shape of an estimate change. The hours range and whether the plan has the task are the handler's
/// checks, because they need the stored plan version.
/// </summary>
internal static class ChangeTaskEstimateValidator
{
    public static IReadOnlyList<ResultError> Validate(ChangeTaskEstimateCommand command) =>
        string.IsNullOrWhiteSpace(command.TaskId) ? [PlanVersionErrors.TaskIdRequired] : [];
}
