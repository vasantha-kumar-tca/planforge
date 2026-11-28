using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>
/// A small stand-in for the agents library's counter, so handler tests see realistic counts without
/// referencing the library. It remembers the last query so tests can check what the handler passed.
/// A member holds a skill when they know it, or any skill of its group, at the minimum proficiency.
/// </summary>
internal sealed class FakeSkillHolderCounter : ISkillHolderCounter
{
    public SkillHolderQuery? LastQuery { get; private set; }

    public IReadOnlyList<SkillHolderCount> Count(SkillHolderQuery query)
    {
        LastQuery = query;

        return
        [
            .. query.SkillKeys.Distinct(StringComparer.Ordinal).Select(key => new SkillHolderCount(key, HoldersOf(query, key))),
        ];
    }

    private static int HoldersOf(SkillHolderQuery query, string key)
    {
        IReadOnlyList<string> equivalentKeys =
            query.ConfirmedGroups.FirstOrDefault(group => group.SkillKeys.Contains(key))?.SkillKeys ?? [key];

        return query.Members.Count(member => member.Skills.Any(skill =>
            skill.Proficiency >= query.MinimumProficiency && equivalentKeys.Contains(skill.SkillKey)));
    }
}
