using System.ComponentModel;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Tasks;

namespace ReqMapper.Agents.Tools;

/// <summary>One task of a draft as <c>validate_task_graph</c> reads it.</summary>
/// <param name="TaskKey">The task's key.</param>
/// <param name="DependsOn">The keys of the tasks it waits for; empty or missing when none.</param>
internal sealed record TaskDependencyArgument(string TaskKey, IReadOnlyList<string>? DependsOn);

/// <summary>
/// The tool <c>validate_task_graph</c>: checks a draft's keys and dependencies with <see cref="TaskGraphValidator"/>. An unusable
/// argument returns an error result that names the rule, never an exception. The verifier checks the same rules again.
/// </summary>
internal static class ValidateTaskGraphTool
{
    /// <summary>The name the model calls the tool by.</summary>
    public const string Name = "validate_task_graph";

    /// <summary>Creates the tool.</summary>
    public static AIFunction Create() =>
        AIFunctionFactory.Create(
            ([Description("Every task of the draft with its key and the keys it depends on.")] IReadOnlyList<TaskDependencyArgument> tasks) => Validate(tasks),
            Name,
            "Checks the dependencies of a draft task list: unique keys, dependencies that exist, no cycle. Call it with your draft before you answer. "
            + "Returns valid, duplicateKeys, unknownDependencies and cycles, or an error that names the rule an argument broke.");

    /// <summary>Checks the draft, or returns the error for an unusable argument.</summary>
    public static object Validate(IReadOnlyList<TaskDependencyArgument>? tasks)
    {
        if (tasks is null || tasks.Count == 0)
        {
            return new ToolError("tasks must list at least one task.");
        }

        if (tasks.Count > TaskBreakdownVerifier.MaxTasks)
        {
            return new ToolError($"tasks must list at most {TaskBreakdownVerifier.MaxTasks} tasks.");
        }

        if (tasks.Any(task => task is null || string.IsNullOrWhiteSpace(task.TaskKey)))
        {
            return new ToolError("every task needs a non-empty taskKey.");
        }

        if (tasks.Any(task => (task.DependsOn ?? []).Any(string.IsNullOrWhiteSpace)))
        {
            return new ToolError("every dependsOn entry must be the non-empty key of another task.");
        }

        return TaskGraphValidator.Check([.. tasks.Select(task => new TaskNode(task.TaskKey.Trim(), [.. (task.DependsOn ?? []).Select(key => key.Trim())]))]);
    }
}
