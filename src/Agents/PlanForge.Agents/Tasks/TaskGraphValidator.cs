namespace PlanForge.Agents.Tasks;

/// <summary>Checks a task graph: unique keys, dependencies that exist, and no cycle (a task that waits, directly or not, for itself).</summary>
internal static class TaskGraphValidator
{
    private enum VisitState
    {
        Unvisited,
        OnPath,
        Done,
    }

    public static TaskGraphCheck Check(IReadOnlyList<TaskNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        List<string> duplicates = [.. nodes.GroupBy(node => node.Key, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key)];
        HashSet<string> keys = new(nodes.Select(node => node.Key), StringComparer.Ordinal);
        List<UnknownDependency> unknown =
        [
            .. nodes.SelectMany(node => node.DependsOn.Distinct(StringComparer.Ordinal)
                .Where(dependency => !keys.Contains(dependency))
                .Select(dependency => new UnknownDependency(node.Key, dependency))),
        ];
        List<IReadOnlyList<string>> cycles = FindCycles(nodes);

        return new TaskGraphCheck(duplicates.Count == 0 && unknown.Count == 0 && cycles.Count == 0, duplicates, unknown, cycles);
    }

    private static List<IReadOnlyList<string>> FindCycles(IReadOnlyList<TaskNode> nodes)
    {
        Dictionary<string, IReadOnlyList<string>> dependencies = new(StringComparer.Ordinal);
        foreach (TaskNode node in nodes)
        {
            dependencies.TryAdd(node.Key, node.DependsOn);
        }

        Dictionary<string, VisitState> state = dependencies.Keys.ToDictionary(key => key, _ => VisitState.Unvisited, StringComparer.Ordinal);
        List<string> path = [];
        List<IReadOnlyList<string>> cycles = [];

        foreach (string key in dependencies.Keys)
        {
            if (state[key] == VisitState.Unvisited)
            {
                Visit(key, dependencies, state, path, cycles);
            }
        }

        return cycles;
    }

    private static void Visit(
        string key,
        Dictionary<string, IReadOnlyList<string>> dependencies,
        Dictionary<string, VisitState> state,
        List<string> path,
        List<IReadOnlyList<string>> cycles)
    {
        state[key] = VisitState.OnPath;
        path.Add(key);

        foreach (string dependency in dependencies[key].Distinct(StringComparer.Ordinal))
        {
            if (!state.TryGetValue(dependency, out VisitState dependencyState))
            {
                continue;
            }

            if (dependencyState == VisitState.OnPath)
            {
                cycles.Add([.. path.Skip(path.IndexOf(dependency)), dependency]);
            }
            else if (dependencyState == VisitState.Unvisited)
            {
                Visit(dependency, dependencies, state, path, cycles);
            }
        }

        path.RemoveAt(path.Count - 1);
        state[key] = VisitState.Done;
    }
}
