using System.Globalization;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.TaskDecomposer;

namespace ReqMapper.Agents.Tasks;

/// <summary>
/// Re-checks the Task Decomposer's proposal and builds the plan tasks. The model only proposes: C# decides the task ids
/// (T1..Tn in proposal order), normalises the skill and layer, and rewrites the dependencies to those ids.
/// </summary>
/// <remarks>
/// A proposal is rejected, with every reason listed so one repair round can fix them all, when it has no task or more
/// than <see cref="MaxTasks"/>, or a task breaks one of these rules: a unique non-empty key, a title of
/// 1 to <see cref="MaxTitleLength"/> characters, a layer of the blueprint, a skill of the vocabulary, a proficiency from
/// <see cref="MinProficiency"/> to <see cref="MaxProficiency"/>, hours above 0 and at most the policy's maximum with at most
/// <see cref="MaxHourDecimals"/> decimals, dependencies on tasks that exist, and no cycle.
/// </remarks>
internal static class TaskBreakdownVerifier
{
    /// <summary>The most tasks a plan may have.</summary>
    public const int MaxTasks = 60;

    /// <summary>The longest task title accepted.</summary>
    public const int MaxTitleLength = 200;

    /// <summary>The lowest proficiency a task may ask for.</summary>
    public const int MinProficiency = 1;

    /// <summary>The highest proficiency a task may ask for.</summary>
    public const int MaxProficiency = 5;

    /// <summary>The most decimals an estimate may have.</summary>
    public const int MaxHourDecimals = 2;

    public static TaskBreakdownVerification Verify(
        TaskBreakdownProposal proposal, TechBlueprint blueprint, SkillVocabulary vocabulary, AllocationPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(blueprint);
        ArgumentNullException.ThrowIfNull(vocabulary);
        ArgumentNullException.ThrowIfNull(policy);

        if (proposal.Tasks.Count is 0 or > MaxTasks)
        {
            return Rejected(Line($"The plan has {proposal.Tasks.Count} tasks; it must have between 1 and {MaxTasks}."));
        }

        List<string> errors = [];
        List<VerifiedTask> verified = [];

        foreach ((ProposedTask proposed, int position) in proposal.Tasks.Select((task, index) => (task, index + 1)))
        {
            if (proposed is null)
            {
                errors.Add(Line($"Task {position} is missing."));
                continue;
            }

            verified.Add(VerifyTask(proposed, position, blueprint, vocabulary, policy, errors));
        }

        CheckGraph(verified, errors);

        return errors.Count > 0 ? Rejected([.. errors]) : new TaskBreakdownVerification(BuildTasks(verified), []);
    }

    private static VerifiedTask VerifyTask(
        ProposedTask proposed, int position, TechBlueprint blueprint, SkillVocabulary vocabulary, AllocationPolicy policy, List<string> errors)
    {
        // The model may send null for any text field; schema validation lets it through, so each is read null-safely.
        string key = Read(proposed.TaskKey);
        string title = Read(proposed.Title);
        string layerName = Read(proposed.Layer);
        string skillName = Read(proposed.SkillName);

        RequireText(key, "task key", position, key, errors);
        RequireText(title, "title", position, key, errors);
        RequireText(layerName, "layer", position, key, errors);
        RequireText(skillName, "skill", position, key, errors);

        if (title.Length > MaxTitleLength)
        {
            errors.Add(Line($"Task {position} ('{key}') has a title longer than {MaxTitleLength} characters."));
        }

        TechChoice? layer = layerName.Length == 0
            ? null
            : blueprint.Choices.FirstOrDefault(choice => string.Equals(choice.Layer, layerName, StringComparison.OrdinalIgnoreCase));
        if (layer is null && layerName.Length > 0)
        {
            errors.Add(Line($"Task {position} ('{key}') names the layer '{layerName}', which is not a layer of the blueprint."));
        }

        VocabularyEntry? skill = skillName.Length == 0 ? null : vocabulary.Resolve(skillName);
        if (skill is null && skillName.Length > 0)
        {
            errors.Add(Line($"Task {position} ('{key}') needs the skill '{skillName}', which is not in the skill vocabulary."));
        }

        CheckProficiency(proposed, position, key, errors);
        CheckHours(proposed, position, key, policy, errors);
        IReadOnlyList<string> dependsOn = ReadDependencies(proposed, position, key, errors);

        return new VerifiedTask(key, title, layer?.Layer ?? string.Empty, skill, proposed.MinimumProficiency, proposed.EstimatedHours, dependsOn);
    }

    private static string Read(string? text) => text?.Trim() ?? string.Empty;

    private static void RequireText(string value, string field, int position, string key, List<string> errors)
    {
        if (value.Length == 0)
        {
            errors.Add(Line($"Task {position} ('{key}') has a null or blank {field}."));
        }
    }

    // Null list elements survive deserialisation, so a null or blank key is reported here, not trimmed.
    // A missing list means no dependencies, as it does for validate_task_graph.
    private static List<string> ReadDependencies(ProposedTask proposed, int position, string key, List<string> errors)
    {
        List<string> dependencies = [];

        foreach (string? dependency in proposed.DependsOn ?? [])
        {
            if (string.IsNullOrWhiteSpace(dependency))
            {
                errors.Add(Line($"Task {position} ('{key}') lists a dependency that is null or blank; each dependency must be the key of another task."));
            }
            else
            {
                dependencies.Add(dependency.Trim());
            }
        }

        return dependencies;
    }

    private static void CheckProficiency(ProposedTask proposed, int position, string key, List<string> errors)
    {
        if (proposed.MinimumProficiency is < MinProficiency or > MaxProficiency)
        {
            errors.Add(Line($"Task {position} ('{key}') has a minimum proficiency of {proposed.MinimumProficiency}; it must be between {MinProficiency} and {MaxProficiency}."));
        }
    }

    private static void CheckHours(ProposedTask proposed, int position, string key, AllocationPolicy policy, List<string> errors)
    {
        decimal hours = proposed.EstimatedHours;

        if (hours <= 0m || hours > policy.MaxTaskHours)
        {
            errors.Add(Line($"Task {position} ('{key}') has an estimate of {hours} hours; it must be above 0 and at most {policy.MaxTaskHours}."));
        }
        else if (decimal.Round(hours, MaxHourDecimals) != hours)
        {
            errors.Add(Line($"Task {position} ('{key}') has an estimate with more than {MaxHourDecimals} decimals."));
        }
    }

    private static void CheckGraph(List<VerifiedTask> tasks, List<string> errors)
    {
        TaskGraphCheck check = TaskGraphValidator.Check([.. tasks.Select(task => new TaskNode(task.Key, task.DependsOn))]);

        errors.AddRange(check.DuplicateKeys.Select(key => Line($"The task key '{key}' is used by more than one task.")));
        errors.AddRange(check.UnknownDependencies.Select(item => Line($"Task '{item.TaskKey}' depends on '{item.DependsOn}', which is not a task key.")));
        errors.AddRange(check.Cycles.Select(cycle => Line($"The tasks depend on each other in a cycle: {string.Join(" -> ", cycle)}.")));
    }

    private static List<PlanTask> BuildTasks(List<VerifiedTask> tasks)
    {
        Dictionary<string, string> idOfKey = tasks
            .Select((task, index) => (task.Key, Id: $"T{index + 1}"))
            .ToDictionary(entry => entry.Key, entry => entry.Id, StringComparer.Ordinal);

        return
        [
            .. tasks.Select((task, index) => new PlanTask(
                $"T{index + 1}",
                task.Title,
                task.Layer,
                task.Skill?.SkillDisplayName ?? string.Empty,
                task.Skill?.SkillKey ?? string.Empty,
                task.MinimumProficiency,
                task.EstimatedHours,
                [.. task.DependsOn.Select(dependency => idOfKey[dependency]).Distinct(StringComparer.Ordinal)])),
        ];
    }

    private static TaskBreakdownVerification Rejected(params IReadOnlyList<string> errors) => new(Tasks: null, errors);

    private static string Line(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private sealed record VerifiedTask(
        string Key,
        string Title,
        string Layer,
        VocabularyEntry? Skill,
        int MinimumProficiency,
        decimal EstimatedHours,
        IReadOnlyList<string> DependsOn);
}
