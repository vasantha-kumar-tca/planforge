using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.SkillAliases;

/// <summary>
/// The confirmed groups of one owner. A skill key belongs to at most one of them, so counts and
/// matching never see a skill through two groups. Suggested and rejected groups are ignored.
/// </summary>
public sealed class ConfirmedAliasGroups
{
    private readonly IReadOnlyList<SkillAliasGroup> _groups;

    /// <param name="groups">Every group of the owner; only the confirmed ones are kept.</param>
    public ConfirmedAliasGroups(IEnumerable<SkillAliasGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);

        _groups = groups.Where(group => group.Status == SkillAliasGroupStatus.Confirmed).ToList();
    }

    /// <summary>Checks a group that is about to be confirmed or created, ignoring its own entry.</summary>
    public Result EnsureNoOverlap(SkillAliasGroup candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        return EnsureNoOverlap(candidate.Id, candidate.AllNames);
    }

    /// <summary>
    /// Checks the names a confirmed group would have after an edit, before the edit is made.
    /// The group's own current entry is ignored.
    /// </summary>
    public Result EnsureNoOverlap(SkillAliasGroupId candidateId, AliasGroupDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return EnsureNoOverlap(candidateId, definition.AllNames);
    }

    // Names are checked in order (canonical first), so the first clash is the one reported.
    private Result EnsureNoOverlap(SkillAliasGroupId candidateId, IEnumerable<SkillName> names)
    {
        SkillAliasGroup[] others = _groups.Where(group => group.Id != candidateId).ToArray();

        foreach (SkillName name in names)
        {
            SkillAliasGroup? clash = others.FirstOrDefault(group => group.AllNames.Contains(name));
            if (clash is not null)
            {
                return Result.Failure(SkillAliasErrors.SkillAlreadyInConfirmedGroup(name, clash.CanonicalName));
            }
        }

        return Result.Success();
    }
}
