using System.Globalization;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.TaskDecomposer;

namespace PlanForge.Agents.Tasks;

/// <summary>One task after its fields were checked. Skill and layer are normalised; dependencies are still keys.</summary>
/// <param name="Key">The model's key, trimmed.</param>
/// <param name="Title">The trimmed title.</param>
/// <param name="Layer">The blueprint's spelling of the layer, or empty when it was not found.</param>
/// <param name="Skill">The vocabulary entry, or <see langword="null"/> when it was not found.</param>
/// <param name="MinimumProficiency">The proposed proficiency.</param>
/// <param name="EstimatedHours">The proposed hours.</param>
/// <param name="DependsOn">The keys of the tasks it waits for.</param>
internal sealed record VerifiedTask(
    string Key,
    string Title,
    string Layer,
    VocabularyEntry? Skill,
    int MinimumProficiency,
    decimal EstimatedHours,
    IReadOnlyList<string> DependsOn);

/// <summary>The field checks of one proposed task. Every problem is added to the error list, so one repair round can fix them all.</summary>
internal static class ProposedTaskChecks
{
    public static VerifiedTask Verify(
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

        if (title.Length > PlanHierarchyVerifier.MaxTitleLength)
        {
            errors.Add(Line($"Task {position} ('{key}') has a title longer than {PlanHierarchyVerifier.MaxTitleLength} characters."));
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

    public static string Read(string? text) => text?.Trim() ?? string.Empty;

    public static string Line(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static void RequireText(string value, string field, int position, string key, List<string> errors)
    {
        if (value.Length == 0)
        {
            errors.Add(Line($"Task {position} ('{key}') has a null or blank {field}."));
        }
    }

    // Null list elements survive deserialisation, so a null or blank key is reported here, not trimmed.
    // A missing list means no dependencies, as it does for validate_plan_hierarchy.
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
        if (proposed.MinimumProficiency is < PlanHierarchyVerifier.MinProficiency or > PlanHierarchyVerifier.MaxProficiency)
        {
            errors.Add(Line($"Task {position} ('{key}') has a minimum proficiency of {proposed.MinimumProficiency}; it must be between {PlanHierarchyVerifier.MinProficiency} and {PlanHierarchyVerifier.MaxProficiency}."));
        }
    }

    private static void CheckHours(ProposedTask proposed, int position, string key, AllocationPolicy policy, List<string> errors)
    {
        decimal hours = proposed.EstimatedHours;

        if (hours <= 0m || hours > policy.MaxTaskHours)
        {
            errors.Add(Line($"Task {position} ('{key}') has an estimate of {hours} hours; it must be above 0 and at most {policy.MaxTaskHours}."));
        }
        else if (decimal.Round(hours, PlanHierarchyVerifier.MaxHourDecimals) != hours)
        {
            errors.Add(Line($"Task {position} ('{key}') has an estimate with more than {PlanHierarchyVerifier.MaxHourDecimals} decimals."));
        }
    }
}
