using System.ComponentModel;
using System.Text.Json.Serialization;

namespace PlanForge.Agents.Agents.TaskDecomposer;

/// <summary>What the Task Decomposer proposes: epics that hold stories that hold tasks. Unverified: keys are the model's own, skills and hours are unchecked.</summary>
/// <param name="Epics">The epics of the plan.</param>
internal sealed record PlanHierarchyProposal(
    [property: JsonRequired, Description("The epics of the plan. Each epic is one capability area and holds stories.")]
    IReadOnlyList<ProposedEpic> Epics);

/// <summary>One epic, as the model wrote it.</summary>
/// <param name="EpicKey">A short key unique among the epics.</param>
/// <param name="Title">A short title.</param>
/// <param name="Description">One plain sentence about the epic, or null.</param>
/// <param name="Stories">The stories of the epic, at least one.</param>
internal sealed record ProposedEpic(
    [property: JsonRequired, Description("A short key unique among the epics, for example identity.")]
    string EpicKey,
    [property: JsonRequired, Description("A short title of the capability area.")]
    string Title,
    [property: JsonRequired, Description("One plain sentence about the epic, or null.")]
    string? Description,
    [property: JsonRequired, Description("The stories of this epic. At least one.")]
    IReadOnlyList<ProposedStory> Stories);

/// <summary>One story, as the model wrote it.</summary>
/// <param name="StoryKey">A short key unique among the stories of the plan.</param>
/// <param name="Title">A short title.</param>
/// <param name="Description">One plain sentence about the story, or null.</param>
/// <param name="Tasks">The tasks of the story, at least one.</param>
internal sealed record ProposedStory(
    [property: JsonRequired, Description("A short key unique among the stories of the whole plan, for example sign-in.")]
    string StoryKey,
    [property: JsonRequired, Description("A short title of the slice of value.")]
    string Title,
    [property: JsonRequired, Description("One plain sentence about the story, or null.")]
    string? Description,
    [property: JsonRequired, Description("The tasks of this story. At least one. A task is in exactly one story.")]
    IReadOnlyList<ProposedTask> Tasks);

/// <summary>One task, as the model wrote it.</summary>
/// <param name="TaskKey">A short key unique within the plan, which other tasks cite in dependsOn.</param>
/// <param name="Title">A short title of the work.</param>
/// <param name="Layer">The layer of the approved blueprint the task belongs to.</param>
/// <param name="SkillName">The skill the task needs, taken from the skill vocabulary.</param>
/// <param name="MinimumProficiency">The lowest proficiency, from 1 to 5, a person needs for the task.</param>
/// <param name="EstimatedHours">The estimate in hours.</param>
/// <param name="DependsOn">The keys of the tasks that must finish first, in any story; empty when none.</param>
internal sealed record ProposedTask(
    [property: JsonRequired, Description("A short key unique within the whole plan, for example api-auth. Other tasks cite it in dependsOn.")]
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
