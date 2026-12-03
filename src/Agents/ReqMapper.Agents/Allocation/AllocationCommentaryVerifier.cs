using System.Text.RegularExpressions;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Agents.ResourceMatcher;

namespace ReqMapper.Agents.Allocation;

/// <summary>
/// Checks the Resource Matcher's explanations against what C# decided (ADR 0014). An explanation survives only if its
/// task exists, it names a member the allocation really gave that task (or none, for a task that is unassigned), and its
/// text is short and carries no number except inside a known task, story or epic id. Only the first explanation for a
/// task and member is kept. The model never changes an assignment; this class only drops what contradicts one.
/// </summary>
internal static partial class AllocationCommentaryVerifier
{
    /// <summary>The explanations that pass, in the order the model wrote them.</summary>
    public static IReadOnlyList<AllocationExplanation> Verify(IReadOnlyList<ProposedExplanation> proposed, AllocationReviewRequest request)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        ArgumentNullException.ThrowIfNull(request);

        HashSet<string> knownIds = KnownIds(request);
        HashSet<(string TaskId, MemberId MemberId)> assigned = [.. request.Allocation.Assignments.Select(a => (a.TaskId, a.MemberId))];
        HashSet<string> unassigned = [.. request.Allocation.Unassigned.Select(u => u.TaskId)];
        HashSet<(string TaskId, MemberId? MemberId)> seen = [];
        List<AllocationExplanation> kept = [];

        foreach (ProposedExplanation explanation in proposed)
        {
            if (!TryParseMember(explanation.MemberId, out MemberId? memberId)
                || !IsExplainable(explanation.TaskId, memberId, assigned, unassigned)
                || !IsAcceptableText(explanation.Text, knownIds)
                || !seen.Add((explanation.TaskId, memberId)))
            {
                continue;
            }

            kept.Add(new AllocationExplanation(explanation.TaskId, memberId, explanation.Text));
        }

        return kept;
    }

    /// <summary>True when <paramref name="text"/> is not blank, within the length cap, and has no number outside a known id.</summary>
    public static bool IsAcceptableText(string? text, IReadOnlySet<string> knownIds)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > AllocationReviewLimits.MaxTextCharacters)
        {
            return false;
        }

        return WordPattern().Matches(text)
            .Select(match => match.Value.TrimEnd('.'))
            .Where(word => word.Any(char.IsDigit))
            .All(knownIds.Contains);
    }

    /// <summary>The task, story and epic ids of the plan, which a text may mention.</summary>
    public static HashSet<string> KnownIds(AllocationReviewRequest request) =>
        [
            .. request.Input.Tasks.Select(task => task.TaskId),
            .. request.Stories.Select(story => story.StoryId),
            .. request.Epics.Select(epic => epic.EpicId),
        ];

    private static bool IsExplainable(
        string taskId, MemberId? memberId, HashSet<(string TaskId, MemberId MemberId)> assigned, HashSet<string> unassigned) =>
        memberId is { } member ? assigned.Contains((taskId, member)) : unassigned.Contains(taskId);

    private static bool TryParseMember(string? text, out MemberId? memberId)
    {
        memberId = null;
        if (text is null)
        {
            return true;
        }

        if (!Guid.TryParse(text, out Guid guid))
        {
            return false;
        }

        memberId = new MemberId(guid);
        return true;
    }

    [GeneratedRegex(@"[\p{L}\p{Nd}.]+")]
    private static partial Regex WordPattern();
}
