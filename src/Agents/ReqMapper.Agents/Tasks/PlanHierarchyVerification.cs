using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Tasks;

/// <summary>The outcome of checking a plan hierarchy proposal: the epics, stories and tasks, or the reasons it was rejected.</summary>
/// <param name="Epics">The epics with C#-assigned ids. Empty when the proposal was rejected.</param>
/// <param name="Stories">The stories with C#-assigned ids. Empty when the proposal was rejected.</param>
/// <param name="Tasks">The verified tasks with C#-assigned ids, or <see langword="null"/> when the proposal was rejected.</param>
/// <param name="Errors">Why it was rejected, one line each. Empty on success.</param>
internal sealed record PlanHierarchyVerification(
    IReadOnlyList<PlanEpic> Epics, IReadOnlyList<PlanStory> Stories, IReadOnlyList<PlanTask>? Tasks, IReadOnlyList<string> Errors)
{
    public bool IsValid => Tasks is not null;
}
