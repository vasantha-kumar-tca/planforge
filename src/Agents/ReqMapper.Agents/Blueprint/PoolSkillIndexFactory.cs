using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Blueprint;

/// <summary>
/// Builds the <see cref="PoolSkillIndex"/> of one planning step from the host's ports. A step takes one snapshot, so
/// the tools the model calls and the verifier that re-checks its answer see the same pool.
/// </summary>
internal sealed class PoolSkillIndexFactory(IResourcePoolSource pool, ISkillAliasSource aliases, ISkillNameNormaliser normaliser)
{
    public async ValueTask<PoolSkillIndex> CreateAsync(CancellationToken cancellationToken)
    {
        PoolSkillSnapshot snapshot = await pool.GetSkillSnapshotAsync(cancellationToken);
        IReadOnlyList<ConfirmedAliasGroup> groups = await aliases.GetConfirmedGroupsAsync(cancellationToken);

        return new PoolSkillIndex(snapshot, groups, normaliser);
    }
}
