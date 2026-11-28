using System.Globalization;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.SkillAliases;

/// <summary>
/// Every named failure of skill alias groups. Validation errors carry a <c>Target</c>:
/// <c>CanonicalName</c>, <c>Aliases</c> or one alias such as <c>Aliases[1]</c>. The last three
/// errors are <see cref="ErrorType.Unavailable"/>: the suggestion could not be made (ADR 0023).
/// </summary>
public static class SkillAliasErrors
{
    public const string CanonicalNameProperty = "CanonicalName";
    public const string AliasesProperty = "Aliases";

    public static ResultError AliasesRequired { get; } = new(
        "SkillAliases.AliasesRequired", "Add at least one alias.", ErrorType.Validation, AliasesProperty);

    public static ResultError TooManyAliases { get; } = new(
        "SkillAliases.TooManyAliases",
        $"A group can have at most {SkillAliasLimits.MaxAliases} aliases.",
        ErrorType.Validation,
        AliasesProperty);

    /// <summary>The alias at the zero-based <paramref name="aliasPosition"/> repeats the canonical name or an earlier alias.</summary>
    public static ResultError DuplicateAlias(SkillName duplicate, SkillName first, int aliasPosition) => new(
        "SkillAliases.DuplicateAlias",
        $"'{duplicate.DisplayName}' is the same skill as '{first.DisplayName}'.",
        ErrorType.Validation,
        AliasTarget(aliasPosition));

    public static ResultError SkillAlreadyInConfirmedGroup(SkillName skill, SkillName confirmedGroupName) => new(
        "SkillAliases.SkillAlreadyInConfirmedGroup",
        $"'{skill.DisplayName}' is already in the confirmed group '{confirmedGroupName.DisplayName}'.",
        ErrorType.Conflict);

    public static ResultError NotSuggested { get; } = new(
        "SkillAliases.NotSuggested",
        "Only a suggested group can be confirmed or rejected.",
        ErrorType.Conflict);

    public static ResultError RejectedGroupNotEditable { get; } = new(
        "SkillAliases.RejectedGroupNotEditable",
        "A rejected group cannot be edited.",
        ErrorType.Conflict);

    public static ResultError GroupNotFound { get; } = new(
        "SkillAliases.GroupNotFound",
        "This alias group no longer exists.",
        ErrorType.NotFound);

    public static ResultError LlmNotConfigured { get; } = new(
        "SkillAliases.LlmNotConfigured",
        "Suggestions need an AI model, and none is configured. You can still create groups by hand.",
        ErrorType.Unavailable);

    public static ResultError LlmUnavailable { get; } = new(
        "SkillAliases.LlmUnavailable",
        "The AI model did not respond. Try again later.",
        ErrorType.Unavailable);

    public static ResultError InvalidModelResponse { get; } = new(
        "SkillAliases.InvalidModelResponse",
        "The AI model gave an answer that could not be used. Try again.",
        ErrorType.Unavailable);

    /// <summary>The target of one alias, such as <c>Aliases[1]</c>.</summary>
    public static string AliasTarget(int aliasPosition) =>
        string.Create(CultureInfo.InvariantCulture, $"{AliasesProperty}[{aliasPosition}]");
}
