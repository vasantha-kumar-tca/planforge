using System.Globalization;

namespace PlanForge.Agents.Tasks;

/// <summary>
/// Checks the tree rules of a plan: every task in exactly one story, every story in one epic, no empty story or
/// epic, no duplicate key, dependencies that exist and no cycle, and the counts within the limits of <see cref="PlanHierarchyVerifier"/>.
/// Blank keys are not reported here; the verifier reports them as field errors.
/// </summary>
internal static class PlanHierarchyValidator
{
    public static PlanHierarchyCheck Check(FlatHierarchy hierarchy)
    {
        ArgumentNullException.ThrowIfNull(hierarchy);

        TaskGraphCheck graph = TaskGraphValidator.Check([.. hierarchy.Tasks.Select(task => new TaskNode(task.Key, task.DependsOn))]);
        List<string> duplicates = DuplicateKeys(hierarchy);
        List<TaskInSeveralStories> several = TasksInSeveralStories(hierarchy);
        List<string> emptyStories = Unused(hierarchy.Stories.Select(story => story.Key), hierarchy.Tasks.Select(task => task.StoryKey));
        List<string> emptyEpics = Unused(hierarchy.Epics.Select(epic => epic.Key), hierarchy.Stories.Select(story => story.EpicKey));
        List<string> overLimits = OverLimits(hierarchy);

        bool valid = duplicates.Count + several.Count + emptyStories.Count + emptyEpics.Count
            + graph.UnknownDependencies.Count + graph.Cycles.Count + overLimits.Count == 0;

        return new PlanHierarchyCheck(valid, duplicates, several, emptyStories, emptyEpics, graph.UnknownDependencies, graph.Cycles, overLimits);
    }

    private static List<string> DuplicateKeys(FlatHierarchy hierarchy) =>
    [
        .. Repeated(hierarchy.Epics.Select(epic => epic.Key)),
        .. Repeated(hierarchy.Stories.Select(story => story.Key)),
        .. hierarchy.Tasks
            .Where(task => task.Key.Length > 0)
            .GroupBy(task => (task.StoryKey, task.Key))
            .Where(group => group.Count() > 1)
            .Select(group => group.Key.Key)
            .Distinct(StringComparer.Ordinal),
    ];

    private static IEnumerable<string> Repeated(IEnumerable<string> keys) =>
        keys.Where(key => key.Length > 0).GroupBy(key => key, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key);

    private static List<string> Unused(IEnumerable<string> parents, IEnumerable<string> usedParentKeys) =>
        [.. parents.Where(key => key.Length > 0).Except(usedParentKeys, StringComparer.Ordinal).Distinct(StringComparer.Ordinal)];

    private static List<TaskInSeveralStories> TasksInSeveralStories(FlatHierarchy hierarchy) =>
    [
        .. hierarchy.Tasks
            .Where(task => task.Key.Length > 0)
            .GroupBy(task => task.Key, StringComparer.Ordinal)
            .Select(group => new TaskInSeveralStories(group.Key, [.. group.Select(task => task.StoryKey).Distinct(StringComparer.Ordinal)]))
            .Where(item => item.StoryKeys.Count > 1),
    ];

    private static List<string> OverLimits(FlatHierarchy hierarchy)
    {
        List<string> findings = [];
        AddWhenOutside(findings, hierarchy.Epics.Count, "epics", PlanHierarchyVerifier.MaxEpics);
        AddWhenOutside(findings, hierarchy.Stories.Count, "stories", PlanHierarchyVerifier.MaxStories);
        AddWhenOutside(findings, hierarchy.Tasks.Count, "tasks", PlanHierarchyVerifier.MaxTasks);

        return findings;
    }

    private static void AddWhenOutside(List<string> findings, int count, string noun, int max)
    {
        if (count < 1 || count > max)
        {
            findings.Add(string.Create(CultureInfo.InvariantCulture, $"The plan has {count} {noun}; it must have between 1 and {max}."));
        }
    }
}
