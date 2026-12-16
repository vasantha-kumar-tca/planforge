using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Helpers.SkillAliases;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Services.SkillAliases;

/// <summary>
/// The skills panel: one row per confirmed group and one per skill in no confirmed group, with how many
/// members hold it. Counts are computed on every read by the agents library's counter (the same rules
/// planning uses, ADR 0013) and never stored. Suggested and Rejected groups change nothing.
/// </summary>
public sealed class GetPoolSkillsHandler(
    ITeamMemberRepository memberRepository,
    ISkillAliasGroupRepository groupRepository,
    ISkillHolderCounter counter)
{
    public async Task<PoolSkillsResponse> HandleAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<TeamMember> members = await memberRepository.ListAsync(cancellationToken);
        SkillAliasGroup[] confirmedGroups =
        [
            .. (await groupRepository.ListAsync(cancellationToken))
                .Where(group => group.Status == SkillAliasGroupStatus.Confirmed),
        ];

        IReadOnlyDictionary<string, string> ungroupedNames = UngroupedSkillNames(members, confirmedGroups);
        string[] keysToCount = [.. confirmedGroups.Select(group => group.CanonicalName.Key), .. ungroupedNames.Keys];

        var query = new SkillHolderQuery(
            [.. members.Select(member => member.ToAgentContract())],
            [.. confirmedGroups.Select(group => group.ToAgentContract())],
            keysToCount,
            Proficiency.Minimum);
        Dictionary<string, int> holderCounts = counter.Count(query)
            .ToDictionary(count => count.SkillKey, count => count.HolderCount, StringComparer.Ordinal);

        IEnumerable<(string Key, PoolSkill Row)> groupRows = confirmedGroups.Select(group => (
            group.CanonicalName.Key,
            new PoolSkill(
                group.CanonicalName.DisplayName,
                holderCounts[group.CanonicalName.Key],
                group.Id.Value,
                [.. group.Aliases.Select(alias => alias.DisplayName)])));
        IEnumerable<(string Key, PoolSkill Row)> ungroupedRows = ungroupedNames.Select(skill => (
            skill.Key,
            new PoolSkill(skill.Value, holderCounts[skill.Key], null, [])));

        // Sorted in C#, so the order never depends on a database collation (AC9).
        return new PoolSkillsResponse(
        [
            .. groupRows.Concat(ungroupedRows)
                .OrderBy(entry => entry.Row.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Key, StringComparer.Ordinal)
                .Select(entry => entry.Row),
        ]);
    }

    private static Dictionary<string, string> UngroupedSkillNames(
        IReadOnlyList<TeamMember> members, SkillAliasGroup[] confirmedGroups)
    {
        HashSet<string> groupedKeys = [.. confirmedGroups.SelectMany(group => group.AllNames).Select(name => name.Key)];

        return PoolSkillNames.ByKey(members)
            .Where(skill => !groupedKeys.Contains(skill.Key))
            .ToDictionary(skill => skill.Key, skill => skill.Value, StringComparer.Ordinal);
    }
}
