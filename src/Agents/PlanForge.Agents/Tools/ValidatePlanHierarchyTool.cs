using System.ComponentModel;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Tasks;

namespace PlanForge.Agents.Tools;

/// <summary>One task of a draft as <c>validate_plan_hierarchy</c> reads it.</summary>
/// <param name="TaskKey">The task's key.</param>
/// <param name="DependsOn">The keys of the tasks it waits for; empty or missing when none.</param>
internal sealed record TaskDependencyArgument(string TaskKey, IReadOnlyList<string>? DependsOn);

/// <summary>One story of a draft as <c>validate_plan_hierarchy</c> reads it.</summary>
/// <param name="StoryKey">The story's key.</param>
/// <param name="Tasks">The story's tasks.</param>
internal sealed record StoryArgument(string StoryKey, IReadOnlyList<TaskDependencyArgument>? Tasks);

/// <summary>One epic of a draft as <c>validate_plan_hierarchy</c> reads it.</summary>
/// <param name="EpicKey">The epic's key.</param>
/// <param name="Stories">The epic's stories.</param>
internal sealed record EpicArgument(string EpicKey, IReadOnlyList<StoryArgument>? Stories);

/// <summary>
/// The tool <c>validate_plan_hierarchy</c>: checks a draft's epics, stories, tasks and dependencies with
/// <see cref="PlanHierarchyFlattener"/> and <see cref="PlanHierarchyValidator"/>. An unusable argument returns an error result that
/// names the rule, never an exception. The verifier checks the same rules again.
/// </summary>
internal static class ValidatePlanHierarchyTool
{
    /// <summary>The name the model calls the tool by.</summary>
    public const string Name = "validate_plan_hierarchy";

    /// <summary>Creates the tool.</summary>
    public static AIFunction Create() =>
        AIFunctionFactory.Create(
            ([Description("Every epic of the draft, with its stories, their tasks, and the keys each task depends on.")] IReadOnlyList<EpicArgument> epics) => Validate(epics),
            Name,
            "Checks the epic, story and task tree of a draft: unique keys, every task in exactly one story, no empty story or epic, "
            + "dependencies that exist, no cycle, and the counts within their limits. Call it with your draft before you answer. "
            + "Returns valid, duplicateKeys, tasksInSeveralStories, emptyStories, emptyEpics,unknownDependencies, cycles and overLimits, "
            + "or an error that names the rule an argument broke.");

    /// <summary>Checks the draft, or returns the error for an unusable argument.</summary>
    public static object Validate(IReadOnlyList<EpicArgument>? epics)
    {
        if (epics is null || epics.Count == 0)
        {
            return new ToolError("epics must list at least one epic.");
        }

        if (epics.Any(epic => epic is null || string.IsNullOrWhiteSpace(epic.EpicKey)))
        {
            return new ToolError("every epic needs a non-empty epicKey.");
        }

        if (epics.Any(epic => (epic.Stories ?? []).Any(story => story is null || string.IsNullOrWhiteSpace(story.StoryKey))))
        {
            return new ToolError("every story needs a non-empty storyKey.");
        }

        List<TaskDependencyArgument?> tasks = [.. epics.SelectMany(epic => epic.Stories ?? []).SelectMany(story => story.Tasks ?? [])];
        if (tasks.Any(task => task is null || string.IsNullOrWhiteSpace(task.TaskKey)))
        {
            return new ToolError("every task needs a non-empty taskKey.");
        }

        if (tasks.Any(task => (task?.DependsOn ?? []).Any(string.IsNullOrWhiteSpace)))
        {
            return new ToolError("every dependsOn entry must be the non-empty key of another task.");
        }

        return PlanHierarchyValidator.Check(PlanHierarchyFlattener.Flatten([.. epics.Select(ToDraft)]));
    }

    private static DraftEpic ToDraft(EpicArgument epic) =>
        new(epic.EpicKey, [.. (epic.Stories ?? []).Select(story => new DraftStory(story.StoryKey, [.. (story.Tasks ?? []).Select(ToNode)]))]);

    private static TaskNode ToNode(TaskDependencyArgument task) => new(task.TaskKey, task.DependsOn ?? []);
}
