using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.SkillAliases.SuggestSkillAliases;

/// <summary>
/// Decides which valid proposals may be stored: none may touch a confirmed skill, and none may repeat
/// a group the owner already has pending (Suggested) or has turned down (Rejected).
/// </summary>
internal sealed class SuggestionScreen
{
    private readonly HashSet<string> _confirmedKeys;
    private readonly List<HashSet<string>> _knownKeySets;

    public SuggestionScreen(IReadOnlyList<SkillAliasGroup> groups)
    {
        _confirmedKeys =
        [
            .. groups
                .Where(group => group.Status == SkillAliasGroupStatus.Confirmed)
                .SelectMany(KeysOf),
        ];
        _knownKeySets =
        [
            .. groups
                .Where(group => group.Status is SkillAliasGroupStatus.Suggested or SkillAliasGroupStatus.Rejected)
                .Select(group => KeysOf(group).ToHashSet(StringComparer.Ordinal)),
        ];
    }

    public bool Allows(AliasGroupDefinition proposal)
    {
        HashSet<string> keys = [.. proposal.AllNames.Select(name => name.Key)];

        return !keys.Overlaps(_confirmedKeys) && !_knownKeySets.Any(keys.SetEquals);
    }

    private static IEnumerable<string> KeysOf(SkillAliasGroup group) => group.AllNames.Select(name => name.Key);
}
