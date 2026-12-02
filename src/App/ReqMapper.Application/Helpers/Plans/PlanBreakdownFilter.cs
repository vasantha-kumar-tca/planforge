using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// A valid filter on the plan: every value that is set must hold for a task to be in scope. <paramref name="Text"/>
/// is already trimmed. <see cref="None"/> puts every task in scope.
/// </summary>
public sealed record PlanBreakdownFilter(string? Text, Guid? Assignee, string? Layer, PlanTaskStatus? Status)
{
    public static PlanBreakdownFilter None { get; } = new(null, null, null, null);

    public bool IsActive => Text is not null || Assignee is not null || Layer is not null || Status is not null;
}
