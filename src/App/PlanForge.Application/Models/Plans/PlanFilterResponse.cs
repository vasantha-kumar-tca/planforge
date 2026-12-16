namespace PlanForge.Application.Models.Plans;

/// <summary>
/// The filter that was applied, normalised (text trimmed, status as its <see cref="PlanTaskStatus"/> name, blank
/// values null), with how many tasks matched. Together with the whole-plan task count it gives "Showing n of m tasks".
/// </summary>
public sealed record PlanFilterResponse(string? Q, Guid? Assignee, string? Layer, string? Status, int MatchedTaskCount);
