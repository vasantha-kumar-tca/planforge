namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// The optional filter of a plan view, as the query values arrive: free text, an assignee, a layer and a
/// <see cref="PlanTaskStatus"/> name (any case). Every value that is set must hold for a task to be shown.
/// </summary>
public sealed record PlanFilterRequest(string? Q, Guid? Assignee, string? Layer, string? Status)
{
    public static PlanFilterRequest None { get; } = new(null, null, null, null);
}
