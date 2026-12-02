using ReqMapper.Agents.Agents.TaskDecomposer;

namespace ReqMapper.Agents.Tasks;

/// <summary>Turns a nested hierarchy into flat lists of keys with parent keys, so the validator checks one shape whatever its source.</summary>
internal static class PlanHierarchyFlattener
{
    /// <summary>Flattens a proposal. Keys are trimmed; a missing key becomes empty.</summary>
    public static FlatHierarchy Flatten(PlanHierarchyProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        return Flatten([.. proposal.Epics.Select(ToDraft)]);
    }

    /// <summary>Flattens drafts in depth-first order. A null epic, story or task is skipped: the caller reports it.</summary>
    public static FlatHierarchy Flatten(IReadOnlyList<DraftEpic?> epics)
    {
        ArgumentNullException.ThrowIfNull(epics);

        List<FlatEpic> flatEpics = [];
        List<FlatStory> flatStories = [];
        List<FlatTask> flatTasks = [];

        foreach (DraftEpic epic in epics.OfType<DraftEpic>())
        {
            string epicKey = Read(epic.Key);
            flatEpics.Add(new FlatEpic(epicKey));

            foreach (DraftStory story in (epic.Stories ?? []).OfType<DraftStory>())
            {
                string storyKey = Read(story.Key);
                flatStories.Add(new FlatStory(storyKey, epicKey));
                flatTasks.AddRange((story.Tasks ?? []).OfType<TaskNode>().Select(task =>
                    new FlatTask(Read(task.Key), storyKey, [.. (task.DependsOn ?? []).Select(Read).Where(dependency => dependency.Length > 0)])));
            }
        }

        return new FlatHierarchy(flatEpics, flatStories, flatTasks);
    }

    private static DraftEpic? ToDraft(ProposedEpic? epic) =>
        epic is null ? null : new DraftEpic(epic.EpicKey, [.. (epic.Stories ?? []).Select(ToDraft)]);

    private static DraftStory? ToDraft(ProposedStory? story) =>
        story is null
            ? null
            : new DraftStory(story.StoryKey, [.. (story.Tasks ?? []).Select(task => task is null ? null : new TaskNode(task.TaskKey, task.DependsOn ?? []))]);

    private static string Read(string? key) => key?.Trim() ?? string.Empty;
}
