using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Matching;

/// <summary>
/// The library's implementation of <see cref="ISkillHolderCounter"/>: a facade over the deterministic
/// matcher, so pool counts and planning agree on what a skill means.
/// </summary>
public sealed class SkillHolderCounter : ISkillHolderCounter
{
    /// <inheritdoc />
    public IReadOnlyList<SkillHolderCount> Count(SkillHolderQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var matcher = new SkillMatcher(query.ConfirmedGroups);

        return
        [
            .. query.SkillKeys
                .Distinct(StringComparer.Ordinal)
                .Select(key => new SkillHolderCount(key, matcher.CountHolders(query.Members, key, query.MinimumProficiency))),
        ];
    }
}
