using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.SkillAliases;

/// <summary>
/// The valid description of an alias group: a canonical name and its aliases. The only way to get
/// one is <see cref="Create"/>, which holds every rule about this data and reports all broken
/// rules at once. No two names share a key, so "C#" and " c# " cannot both appear, and an alias
/// equal to the canonical name counts as a duplicate.
/// </summary>
public sealed record AliasGroupDefinition
{
    private AliasGroupDefinition(SkillName canonicalName, IReadOnlyList<SkillName> aliases)
    {
        CanonicalName = canonicalName;
        Aliases = aliases;
    }

    public SkillName CanonicalName { get; }

    /// <summary>The aliases in the order they were entered.</summary>
    public IReadOnlyList<SkillName> Aliases { get; }

    /// <summary>The canonical name followed by the aliases.</summary>
    public IEnumerable<SkillName> AllNames => Aliases.Prepend(CanonicalName);

    public static Result<AliasGroupDefinition> Create(string canonicalName, IReadOnlyList<string> aliases)
    {
        ArgumentNullException.ThrowIfNull(aliases);

        var errors = new List<ResultError>();
        SkillName? canonical = ValidateName(canonicalName, SkillAliasErrors.CanonicalNameProperty, errors);
        IReadOnlyList<SkillName> validAliases = ValidateAliases(aliases, canonical, errors);

        if (errors.Count > 0 || canonical is null)
        {
            return Result.Failure<AliasGroupDefinition>(errors);
        }

        return Result.Success(new AliasGroupDefinition(canonical, validAliases));
    }

    private static List<SkillName> ValidateAliases(
        IReadOnlyList<string> entries, SkillName? canonical, List<ResultError> errors)
    {
        if (entries.Count == 0)
        {
            errors.Add(SkillAliasErrors.AliasesRequired);
        }
        else if (entries.Count > SkillAliasLimits.MaxAliases)
        {
            errors.Add(SkillAliasErrors.TooManyAliases);
        }

        var aliases = new List<SkillName>(entries.Count);
        var firstByKey = new Dictionary<string, SkillName>(StringComparer.Ordinal);
        if (canonical is not null)
        {
            firstByKey.Add(canonical.Key, canonical);
        }

        for (int position = 0; position < entries.Count; position++)
        {
            SkillName? alias = ValidateName(entries[position], SkillAliasErrors.AliasTarget(position), errors);
            if (alias is null)
            {
                continue;
            }

            if (firstByKey.TryGetValue(alias.Key, out SkillName? first))
            {
                errors.Add(SkillAliasErrors.DuplicateAlias(alias, first, position));
                continue;
            }

            firstByKey.Add(alias.Key, alias);
            aliases.Add(alias);
        }

        return aliases;
    }

    // SkillName names only its own property ("Name"); here the error belongs to the field the name came from.
    private static SkillName? ValidateName(string name, string target, List<ResultError> errors)
    {
        Result<SkillName> result = SkillName.Create(name);
        errors.AddRange(result.Errors.Select(error => error with { Target = target }));
        return result.IsSuccess ? result.Value : null;
    }
}
