using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Allocation;

/// <summary>
/// Chooses the owner of each story (ADR 0040). The owner is the member with the most assigned hours in the story. On a
/// tie, the member with more of the story's tasks wins, then the lowest member id. Owning a story uses no capacity, and
/// a story with no assigned task has no owner. The result does not depend on the order of the input.
/// </summary>
internal static class StoryOwnerSelector
{
    /// <summary>Picks the owners from <paramref name="assignments"/>, in ordinal story id order (S1.10 sorts before S1.2). The input is assumed valid.</summary>
    public static IReadOnlyList<StoryOwner> Select(IReadOnlyList<PlanTask> tasks, IReadOnlyList<Assignment> assignments)
    {
        Dictionary<string, string> storyOfTask = tasks.ToDictionary(task => task.TaskId, task => task.StoryId, StringComparer.Ordinal);

        return
        [
            .. assignments
                .GroupBy(assignment => storyOfTask[assignment.TaskId], StringComparer.Ordinal)
                .OrderBy(story => story.Key, StringComparer.Ordinal)
                .Select(story => ToOwner(story.Key, Largest(story))),
        ];
    }

    private static StoryOwner ToOwner(string storyId, MemberShare share) => new(storyId, share.MemberId, share.Hours);

    private static MemberShare Largest(IEnumerable<Assignment> storyAssignments) =>
        storyAssignments
            .GroupBy(assignment => assignment.MemberId)
            .Select(member => new MemberShare(member.Key, member.Sum(assignment => assignment.Hours), member.Select(assignment => assignment.TaskId).Distinct(StringComparer.Ordinal).Count()))
            .OrderByDescending(share => share.Hours)
            .ThenByDescending(share => share.TaskCount)
            .ThenBy(share => share.MemberId.Value.ToString("D"), StringComparer.Ordinal)
            .First();

    private sealed record MemberShare(MemberId MemberId, decimal Hours, int TaskCount);
}
