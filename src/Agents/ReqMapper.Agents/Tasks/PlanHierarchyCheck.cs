namespace ReqMapper.Agents.Tasks;

/// <summary>A task key used in more than one story.</summary>
/// <param name="TaskKey">The task's key.</param>
/// <param name="StoryKeys">The stories it appears in.</param>
internal sealed record TaskInSeveralStories(string TaskKey, IReadOnlyList<string> StoryKeys);

/// <summary>What <see cref="PlanHierarchyValidator"/> found. It is also the result the <c>validate_plan_hierarchy</c> tool shows the model.</summary>
/// <param name="Valid">Whether every list is empty.</param>
/// <param name="DuplicateKeys">Epic or story keys used twice, and task keys used twice in one story.</param>
/// <param name="TasksInSeveralStories">Task keys that appear in more than one story.</param>
/// <param name="EmptyStories">Stories with no task.</param>
/// <param name="EmptyEpics">Epics with no story.</param>
/// <param name="UnknownDependencies">Dependencies on tasks that do not exist.</param>
/// <param name="Cycles">Each dependency cycle as the keys along it, ending with the key it started from.</param>
/// <param name="OverLimits">Counts outside their limits, one sentence each.</param>
internal sealed record PlanHierarchyCheck(
    bool Valid,
    IReadOnlyList<string> DuplicateKeys,
    IReadOnlyList<TaskInSeveralStories> TasksInSeveralStories,
    IReadOnlyList<string> EmptyStories,
    IReadOnlyList<string> EmptyEpics,
    IReadOnlyList<UnknownDependency> UnknownDependencies,
    IReadOnlyList<IReadOnlyList<string>> Cycles,
    IReadOnlyList<string> OverLimits);
