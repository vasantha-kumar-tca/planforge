using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.SkillAliases;

namespace PlanForge.Agents.Agents.SkillAliasSuggester;

/// <summary>
/// The C# check of what the model proposed (ADR 0014, Verifier). A proposal is kept only as far as it holds
/// these rules, whatever the model wrote:
/// <list type="bullet">
/// <item>An alias counts only if it normalises to the key of a requested skill; invented names are dropped.
/// The canonical name may be new.</item>
/// <item>Duplicate names, and an alias equal to the canonical name, are removed.</item>
/// <item>A group must link at least two requested skills (its aliases, plus the canonical name when it is a
/// requested skill); smaller groups are dropped.</item>
/// <item>A skill is in one group per batch: the first group that names it wins, and a later group whose
/// canonical name is already taken is dropped.</item>
/// </list>
/// Names in the result are the requested display names, so they match what the team typed.
/// Every group dropped as a whole is counted; a single dropped alias is not. A null group or alias in the
/// model's JSON (which the serializer lets through inside a collection) is unusable output: a null group is
/// dropped and counted, a null alias is dropped.
/// </summary>
internal sealed class AliasProposalVerifier(ISkillNameNormaliser normaliser)
{
    public AliasSuggestions Verify(AliasProposal proposal, IReadOnlyList<string> requestedNames)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(requestedNames);

        Dictionary<string, string> requestedByKey = IndexByKey(requestedNames);
        HashSet<string> claimedKeys = new(StringComparer.Ordinal);
        List<ProposedAliasGroup> accepted = [];
        int discardedGroupCount = 0;

        foreach (AliasProposalGroup? group in proposal.Groups)
        {
            if (group is not null && VerifyGroup(group, requestedByKey, claimedKeys) is { } verified)
            {
                accepted.Add(verified);
            }
            else
            {
                discardedGroupCount++;
            }
        }

        return new AliasSuggestions(AliasSuggestionOutcome.Completed, accepted, discardedGroupCount, requestedNames.Count);
    }

    private Dictionary<string, string> IndexByKey(IReadOnlyList<string> names)
    {
        Dictionary<string, string> byKey = new(StringComparer.Ordinal);

        foreach (string name in names)
        {
            string key = normaliser.ToKey(name);
            if (!string.IsNullOrWhiteSpace(key))
            {
                byKey.TryAdd(key, name);
            }
        }

        return byKey;
    }

    private ProposedAliasGroup? VerifyGroup(AliasProposalGroup group, Dictionary<string, string> requestedByKey, HashSet<string> claimedKeys)
    {
        string canonicalName = group.CanonicalName.Trim();
        string canonicalKey = normaliser.ToKey(canonicalName);

        if (string.IsNullOrWhiteSpace(canonicalKey) || claimedKeys.Contains(canonicalKey))
        {
            return null;
        }

        string[] aliasKeys =
        [
            .. group.Aliases
                .OfType<string>()
                .Select(normaliser.ToKey)
                .Where(key => key != canonicalKey && requestedByKey.ContainsKey(key) && !claimedKeys.Contains(key))
                .Distinct(StringComparer.Ordinal),
        ];
        bool canonicalIsRequested = requestedByKey.ContainsKey(canonicalKey);
        int linkedSkillCount = aliasKeys.Length + (canonicalIsRequested ? 1 : 0);

        if (linkedSkillCount < MinimumLinkedSkills)
        {
            return null;
        }

        claimedKeys.Add(canonicalKey);
        claimedKeys.UnionWith(aliasKeys);

        return new ProposedAliasGroup(
            canonicalIsRequested ? requestedByKey[canonicalKey] : canonicalName,
            [.. aliasKeys.Select(key => requestedByKey[key])]);
    }

    private const int MinimumLinkedSkills = 2;
}
