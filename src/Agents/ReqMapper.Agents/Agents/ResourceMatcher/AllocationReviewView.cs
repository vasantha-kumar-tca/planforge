using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Agents.ResourceMatcher;

/// <summary>The hierarchy and tasks of the plan as the Resource Matcher reads them: plain data for the user message.</summary>
/// <param name="Epics">The epics.</param>
/// <param name="Stories">The stories, each in one epic.</param>
/// <param name="Tasks">The tasks, each in one story.</param>
internal sealed record MatcherPlan(IReadOnlyList<MatcherEpic> Epics, IReadOnlyList<MatcherStory> Stories, IReadOnlyList<MatcherTask> Tasks)
{
    /// <summary>The plan as the model reads it. Shared by every agent that reviews a plan version.</summary>
    public static MatcherPlan From(IReadOnlyList<PlanEpic> epics, IReadOnlyList<PlanStory> stories, IReadOnlyList<PlanTask> tasks) =>
        new(
            [.. epics.Select(epic => new MatcherEpic(epic.EpicId, epic.Title))],
            [.. stories.Select(story => new MatcherStory(story.StoryId, story.EpicId, story.Title))],
            [.. tasks.Select(task => new MatcherTask(
                task.TaskId, task.StoryId, task.Title, task.Layer, task.SkillName, task.SkillKey, task.MinimumProficiency, task.EstimatedHours, task.DependsOn))]);
}

/// <summary>One epic of the plan.</summary>
/// <param name="EpicId">The epic id, for example E1.</param>
/// <param name="Title">The title. Untrusted text.</param>
internal sealed record MatcherEpic(string EpicId, string Title);

/// <summary>One story of the plan.</summary>
/// <param name="StoryId">The story id, for example S1.2.</param>
/// <param name="EpicId">The epic of the story.</param>
/// <param name="Title">The title. Untrusted text.</param>
internal sealed record MatcherStory(string StoryId, string EpicId, string Title);

/// <summary>One task of the plan.</summary>
/// <param name="TaskId">The task id, for example T3.</param>
/// <param name="StoryId">The story of the task.</param>
/// <param name="Title">The title. Untrusted text.</param>
/// <param name="Layer">The layer of the blueprint.</param>
/// <param name="SkillName">The skill the task needs, as a person reads it.</param>
/// <param name="SkillKey">The normalised skill key the members' skills use.</param>
/// <param name="MinimumProficiency">The lowest proficiency a member needs.</param>
/// <param name="EstimatedHours">The estimate in hours.</param>
/// <param name="DependsOn">The ids of the tasks that must finish first.</param>
internal sealed record MatcherTask(
    string TaskId,
    string StoryId,
    string Title,
    string Layer,
    string SkillName,
    string SkillKey,
    int MinimumProficiency,
    decimal EstimatedHours,
    IReadOnlyList<string> DependsOn);

/// <summary>One member of the pool, by id only.</summary>
/// <param name="MemberId">The member id. The model never sees a name.</param>
/// <param name="Skills">The skills the member holds.</param>
/// <param name="AvailableHours">The hours the plan may assign to the member.</param>
/// <param name="AssignedHours">The hours the allocation assigns to the member.</param>
internal sealed record MatcherMember(string MemberId, IReadOnlyList<MatcherSkill> Skills, decimal AvailableHours, decimal AssignedHours);

/// <summary>One skill of a member.</summary>
/// <param name="SkillKey">The normalised skill key.</param>
/// <param name="Proficiency">The proficiency.</param>
internal sealed record MatcherSkill(string SkillKey, int Proficiency);

/// <summary>The allocation C# computed.</summary>
/// <param name="Assignments">Who does what.</param>
/// <param name="Unassigned">Tasks nobody holds, with the reason.</param>
/// <param name="StoryOwners">The owner of each story that has an assigned task.</param>
/// <param name="Pins">The pins the user set, which the allocation honours or reports.</param>
internal sealed record MatcherAllocation(
    IReadOnlyList<MatcherAssignment> Assignments,
    IReadOnlyList<MatcherUnassigned> Unassigned,
    IReadOnlyList<MatcherStoryOwner> StoryOwners,
    IReadOnlyList<MatcherPin> Pins);

/// <summary>Hours of a task given to a member.</summary>
/// <param name="TaskId">The task.</param>
/// <param name="MemberId">The member.</param>
/// <param name="Hours">The hours.</param>
internal sealed record MatcherAssignment(string TaskId, string MemberId, decimal Hours);

/// <summary>A task nobody took.</summary>
/// <param name="TaskId">The task.</param>
/// <param name="Reason">The name of the unassigned reason.</param>
internal sealed record MatcherUnassigned(string TaskId, string Reason);

/// <summary>The owner of a story.</summary>
/// <param name="StoryId">The story.</param>
/// <param name="MemberId">The owner.</param>
internal sealed record MatcherStoryOwner(string StoryId, string MemberId);

/// <summary>A pin the user set.</summary>
/// <param name="TaskId">The task.</param>
/// <param name="MemberId">The member it is pinned to.</param>
internal sealed record MatcherPin(string TaskId, string MemberId);
