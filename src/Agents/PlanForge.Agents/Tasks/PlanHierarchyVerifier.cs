using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.TaskDecomposer;
using static PlanForge.Agents.Tasks.ProposedTaskChecks;

namespace PlanForge.Agents.Tasks;

/// <summary>
/// Re-checks the Task Decomposer's proposal and builds the epics, stories and tasks. The model only proposes: C# decides the
/// ids (<c>E1..</c>, <c>S1.1..</c> and plan-wide <c>T1..</c>, depth-first in proposal order), normalises skill and layer, and
/// rewrites the dependencies to task ids.
/// </summary>
/// <remarks>
/// A proposal is rejected, with every reason listed so one repair round can fix them all, when it breaks a field rule (see
/// <see cref="ProposedTaskChecks"/>, and for epics and stories a non-blank title of at most <see cref="MaxTitleLength"/> characters
/// and a description of at most <see cref="MaxDescriptionLength"/>) or a rule of <see cref="PlanHierarchyValidator"/>: a task in
/// exactly one story, a story in one epic, no empty story or epic, no duplicate key, known dependencies, no cycle, and the counts
/// within <see cref="MaxEpics"/>, <see cref="MaxStories"/> and <see cref="MaxTasks"/>.
/// </remarks>
internal static class PlanHierarchyVerifier
{
    /// <summary>The most epics a plan may have.</summary>
    public const int MaxEpics = 12;

    /// <summary>The most stories a plan may have.</summary>
    public const int MaxStories = 40;

    /// <summary>The most tasks a plan may have.</summary>
    public const int MaxTasks = 60;

    /// <summary>The longest title accepted for an epic, a story or a task.</summary>
    public const int MaxTitleLength = 200;

    /// <summary>The longest description accepted for an epic or a story.</summary>
    public const int MaxDescriptionLength = 300;

    /// <summary>The lowest proficiency a task may ask for.</summary>
    public const int MinProficiency = 1;

    /// <summary>The highest proficiency a task may ask for.</summary>
    public const int MaxProficiency = 5;

    /// <summary>The most decimals an estimate may have.</summary>
    public const int MaxHourDecimals = 2;

    public static PlanHierarchyVerification Verify(
        PlanHierarchyProposal proposal, TechBlueprint blueprint, SkillVocabulary vocabulary, AllocationPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(blueprint);
        ArgumentNullException.ThrowIfNull(vocabulary);
        ArgumentNullException.ThrowIfNull(policy);

        List<string> errors = [];
        List<PlanEpic> epics = [];
        List<PlanStory> stories = [];
        List<(string StoryId, VerifiedTask Task)> verified = [];

        foreach ((ProposedEpic? epic, int epicNumber) in proposal.Epics.Select((epic, index) => (epic, index + 1)))
        {
            if (epic is null)
            {
                errors.Add(Line($"Epic {epicNumber} is missing."));
                continue;
            }

            string epicId = $"E{epicNumber}";
            epics.Add(new PlanEpic(epicId, Read(epic.Title), Describe(epic.Description)));
            CheckGroup($"Epic {epicNumber}", epic.EpicKey, epic.Title, epic.Description, errors);

            foreach ((ProposedStory? story, int storyNumber) in (epic.Stories ?? []).Select((story, index) => (story, index + 1)))
            {
                VerifyStory(story, epicId, storyNumber, epicNumber, new Context(blueprint, vocabulary, policy, errors), stories, verified);
            }
        }

        errors.AddRange(Describe(PlanHierarchyValidator.Check(PlanHierarchyFlattener.Flatten(proposal))));

        return errors.Count > 0
            ? new PlanHierarchyVerification([], [], Tasks: null, errors)
            : new PlanHierarchyVerification(epics, stories, BuildTasks(verified), []);
    }

    private static void VerifyStory(
        ProposedStory? story, string epicId, int storyNumber, int epicNumber, Context context, List<PlanStory> stories, List<(string StoryId, VerifiedTask Task)> verified)
    {
        if (story is null)
        {
            context.Errors.Add(Line($"Story {epicNumber}.{storyNumber} is missing."));
            return;
        }

        string storyId = $"S{epicNumber}.{storyNumber}";
        stories.Add(new PlanStory(storyId, epicId, Read(story.Title), Describe(story.Description)));
        CheckGroup($"Story {storyId}", story.StoryKey, story.Title, story.Description, context.Errors);

        foreach (ProposedTask? task in story.Tasks ?? [])
        {
            int position = verified.Count + 1;
            if (task is null)
            {
                context.Errors.Add(Line($"Task {position} is missing."));
                continue;
            }

            verified.Add((storyId, ProposedTaskChecks.Verify(task, position, context.Blueprint, context.Vocabulary, context.Policy, context.Errors)));
        }
    }

    private static void CheckGroup(string label, string? key, string? title, string? description, List<string> errors)
    {
        string name = $"{label} ('{Read(key)}')";

        if (Read(key).Length == 0)
        {
            errors.Add(Line($"{label} has a null or blank key."));
        }

        if (Read(title).Length == 0)
        {
            errors.Add(Line($"{name} has a null or blank title."));
        }
        else if (Read(title).Length > MaxTitleLength)
        {
            errors.Add(Line($"{name} has a title longer than {MaxTitleLength} characters."));
        }

        if (Read(description).Length > MaxDescriptionLength)
        {
            errors.Add(Line($"{name} has a description longer than {MaxDescriptionLength} characters."));
        }
    }

    private static string? Describe(string? description) => string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static List<string> Describe(PlanHierarchyCheck check) =>
    [
        .. check.OverLimits,
        .. check.DuplicateKeys.Select(key => Line($"The key '{key}' is used more than once where it must be unique.")),
        .. check.TasksInSeveralStories.Select(item => Line($"The task '{item.TaskKey}' is in more than one story ({string.Join(", ", item.StoryKeys)}); a task belongs to exactly one story.")),
        .. check.EmptyStories.Select(key => Line($"The story '{key}' has no task; every story needs at least one.")),
        .. check.EmptyEpics.Select(key => Line($"The epic '{key}' has no story; every epic needs at least one.")),
        .. check.UnknownDependencies.Select(item => Line($"Task '{item.TaskKey}' depends on '{item.DependsOn}', which is not a task key.")),
        .. check.Cycles.Select(cycle => Line($"The tasks depend on each other in a cycle: {string.Join(" -> ", cycle)}.")),
    ];

    private static List<PlanTask> BuildTasks(List<(string StoryId, VerifiedTask Task)> verified)
    {
        Dictionary<string, string> idOfKey = verified
            .Select((entry, index) => (entry.Task.Key, Id: $"T{index + 1}"))
            .ToDictionary(entry => entry.Key, entry => entry.Id, StringComparer.Ordinal);

        return
        [
            .. verified.Select((entry, index) => new PlanTask(
                $"T{index + 1}",
                entry.StoryId,
                entry.Task.Title,
                entry.Task.Layer,
                entry.Task.Skill?.SkillDisplayName ?? string.Empty,
                entry.Task.Skill?.SkillKey ?? string.Empty,
                entry.Task.MinimumProficiency,
                entry.Task.EstimatedHours,
                [.. entry.Task.DependsOn.Select(dependency => idOfKey[dependency]).Distinct(StringComparer.Ordinal)])),
        ];
    }

    private sealed record Context(TechBlueprint Blueprint, SkillVocabulary Vocabulary, AllocationPolicy Policy, List<string> Errors);
}
