using System.ComponentModel;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Blueprint;

namespace PlanForge.Agents.Tools;

/// <summary>What <c>count_skill_holders</c> returns when it counts.</summary>
/// <param name="SkillKey">The key the skill name normalised to.</param>
/// <param name="HolderCount">How many pool members hold the skill.</param>
/// <param name="MatchedThroughAlias">Whether a confirmed alias added holders beyond the exact name.</param>
internal sealed record SkillHolderResult(string SkillKey, int HolderCount, bool MatchedThroughAlias);

/// <summary>What <c>count_skill_holders</c> returns for an argument it cannot use.</summary>
/// <param name="Error">The rule the argument broke, written for the model.</param>
internal sealed record ToolError(string Error);

/// <summary>
/// The tool <c>count_skill_holders</c>: counts how many pool members hold one skill. An invalid argument returns an
/// error result that names the rule, never an exception.
/// </summary>
internal static class CountSkillHoldersTool
{
    /// <summary>The name the model calls the tool by.</summary>
    public const string Name = "count_skill_holders";

    /// <summary>The lowest proficiency a member can have.</summary>
    public const int MinProficiency = 1;

    /// <summary>The highest proficiency a member can have.</summary>
    public const int MaxProficiency = 5;

    /// <summary>Creates the tool over one step's pool index.</summary>
    public static AIFunction Create(PoolSkillIndex pool)
    {
        ArgumentNullException.ThrowIfNull(pool);

        return AIFunctionFactory.Create(
            (
                [Description("The skill to count, for example Azure or PostgreSQL. Not empty.")] string skillName,
                [Description("Only count members with at least this proficiency, from 1 to 5. Leave out to count any proficiency.")] int? minimumProficiency = null) =>
                Count(pool, skillName, minimumProficiency),
            Name,
            "Counts how many members of the resource pool hold one skill, treating confirmed aliases as one skill. "
            + "Returns skillKey, holderCount and matchedThroughAlias, or an error that names the rule an argument broke.");
    }

    /// <summary>Counts the holders, or returns the error for an unusable argument.</summary>
    public static object Count(PoolSkillIndex pool, string? skillName, int? minimumProficiency)
    {
        ArgumentNullException.ThrowIfNull(pool);

        if (string.IsNullOrWhiteSpace(skillName))
        {
            return new ToolError("skillName must not be empty.");
        }

        if (skillName.Trim().Length > BlueprintVerifier.MaxNameLength)
        {
            return new ToolError($"skillName must be at most {BlueprintVerifier.MaxNameLength} characters.");
        }

        if (minimumProficiency is < MinProficiency or > MaxProficiency)
        {
            return new ToolError($"minimumProficiency must be between {MinProficiency} and {MaxProficiency}.");
        }

        int minimum = minimumProficiency ?? PoolSkillIndex.AnyProficiency;
        string key = pool.KeyOf(skillName.Trim());

        return new SkillHolderResult(key, pool.CountHolders(key, minimum), pool.MatchedThroughAlias(key, minimum));
    }
}
