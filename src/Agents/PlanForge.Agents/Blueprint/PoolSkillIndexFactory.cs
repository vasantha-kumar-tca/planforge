using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Blueprint;

/// <summary>
/// Builds the <see cref="PoolSkillIndex"/> of one planning step from the host's ports. A step takes one snapshot of the run's part of the pool, so
/// the tools the model calls and the verifier that re-checks its answer see the same pool.
/// </summary>
internal sealed class PoolSkillIndexFactory(IResourcePoolSource pool, ISkillAliasSource aliases, ISkillNameNormaliser normaliser)
{
    public async ValueTask<PoolSkillIndex> CreateAsync(PlanningPoolScope? scope, CancellationToken cancellationToken)
    {
        PlanningPoolScope effective = scope ?? PlanningPoolScope.EntirePool;
        PoolSkillSnapshot snapshot = await pool.GetSkillSnapshotAsync(effective.MemberIds, cancellationToken);
        IReadOnlyList<ConfirmedAliasGroup> groups = await aliases.GetConfirmedGroupsAsync(cancellationToken);

        return new PoolSkillIndex(snapshot, groups, normaliser, effective.Strategy);
    }
}
