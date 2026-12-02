namespace ReqMapper.Agents.Tasks;

/// <summary>A dependency that points at a task which is not in the list.</summary>
/// <param name="TaskKey">The task that has the dependency.</param>
/// <param name="DependsOn">The key it points at.</param>
internal sealed record UnknownDependency(string TaskKey, string DependsOn);

/// <summary>What <see cref="TaskGraphValidator"/> found. It is also the result the <c>validate_task_graph</c> tool shows the model.</summary>
/// <param name="Valid">Whether the graph has unique keys, only known dependencies and no cycle.</param>
/// <param name="DuplicateKeys">Keys used by more than one task.</param>
/// <param name="UnknownDependencies">Dependencies on tasks that do not exist.</param>
/// <param name="Cycles">Each cycle as the keys along it, ending with the key it started from.</param>
internal sealed record TaskGraphCheck(
    bool Valid,
    IReadOnlyList<string> DuplicateKeys,
    IReadOnlyList<UnknownDependency> UnknownDependencies,
    IReadOnlyList<IReadOnlyList<string>> Cycles);
