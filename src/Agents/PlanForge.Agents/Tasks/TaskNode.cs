namespace PlanForge.Agents.Tasks;

/// <summary>One task as the graph check sees it: its key and the keys of the tasks it waits for.</summary>
/// <param name="Key">The task's key.</param>
/// <param name="DependsOn">The keys of the tasks that must finish first.</param>
internal sealed record TaskNode(string Key, IReadOnlyList<string> DependsOn);
