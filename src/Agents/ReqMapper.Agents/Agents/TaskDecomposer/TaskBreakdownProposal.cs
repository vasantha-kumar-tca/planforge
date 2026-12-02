using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ReqMapper.Agents.Agents.TaskDecomposer;

/// <summary>What the Task Decomposer proposes. Unverified: keys are the model's own, skills and hours are unchecked.</summary>
/// <param name="Tasks">The technical tasks of the plan.</param>
internal sealed record TaskBreakdownProposal(
    [property: JsonRequired, Description("The technical tasks that build the solution, between 1 and 60.")]
    IReadOnlyList<ProposedTask> Tasks);

/// <summary>One task, as the model wrote it.</summary>
/// <param name="TaskKey">A short key unique within the list, which other tasks cite in dependsOn.</param>
/// <param name="Title">A short title of the work.</param>
/// <param name="Layer">The layer of the approved blueprint the task belongs to.</param>
/// <param name="SkillName">The skill the task needs, taken from the skill vocabulary.</param>
/// <param name="MinimumProficiency">The lowest proficiency, from 1 to 5, a person needs for the task.</param>
/// <param name="EstimatedHours">The estimate in hours.</param>
/// <param name="DependsOn">The keys of the tasks that must finish first; empty when none.</param>
internal sealed record ProposedTask(
    [property: JsonRequired, Description("A short key unique within the list, for example api-auth. Other tasks cite it in dependsOn.")]
    string TaskKey,
    [property: JsonRequired, Description("A short title of the work, at most 200 characters.")]
    string Title,
    [property: JsonRequired, Description("The layer of the approved blueprint this task belongs to, written exactly as in the blueprint.")]
    string Layer,
    [property: JsonRequired, Description("The skill the task needs, taken from the skill vocabulary.")]
    string SkillName,
    [property: JsonRequired, Description("The lowest proficiency a person needs for the task, from 1 (beginner) to 5 (expert).")]
    int MinimumProficiency,
    [property: JsonRequired, Description("Your estimate in hours, above 0, with at most 2 decimals.")]
    decimal EstimatedHours,
    [property: JsonRequired, Description("The keys of the tasks that must finish first. An empty list when none.")]
    IReadOnlyList<string> DependsOn);
