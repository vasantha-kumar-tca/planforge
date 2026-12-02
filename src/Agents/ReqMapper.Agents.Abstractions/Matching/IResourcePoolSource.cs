namespace ReqMapper.Agents.Abstractions.Matching;

/// <summary>A port the host implements: reads the skills of the current resource pool.</summary>
public interface IResourcePoolSource
{
    /// <summary>Reads the pool's skills.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>A snapshot of the members' skills and the distinct skill names.</returns>
    ValueTask<PoolSkillSnapshot> GetSkillSnapshotAsync(CancellationToken cancellationToken);

    /// <summary>Reads what the allocator needs: skills, weekly capacity and leave per member, and the confirmed aliases.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The availability of the pool.</returns>
    ValueTask<PoolAvailability> GetAvailabilityAsync(CancellationToken cancellationToken);
}
