using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Tests.TestDoubles;

/// <summary>
/// A host pool source for tests: always the same snapshot and availability (empty unless given), a count of how often
/// it was read, and the member scope of each read. Like a real host it returns only the asked-for members of the
/// availability; a snapshot carries no member IDs, so it is returned whole and only the request is recorded.
/// </summary>
internal sealed class InMemoryResourcePoolSource(PoolSkillSnapshot snapshot, PoolAvailability? availability = null) : IResourcePoolSource
{
    public int Reads { get; private set; }

    /// <summary>The member IDs of every snapshot request, in order; a <see langword="null"/> entry asked for the whole pool.</summary>
    public List<IReadOnlyList<MemberId>?> SnapshotRequests { get; } = [];

    /// <summary>The member IDs of every availability request, in order; a <see langword="null"/> entry asked for the whole pool.</summary>
    public List<IReadOnlyList<MemberId>?> AvailabilityRequests { get; } = [];

    public ValueTask<PoolSkillSnapshot> GetSkillSnapshotAsync(IReadOnlyList<MemberId>? memberIds, CancellationToken cancellationToken)
    {
        Reads++;
        SnapshotRequests.Add(memberIds);

        return ValueTask.FromResult(snapshot);
    }

    public ValueTask<PoolAvailability> GetAvailabilityAsync(IReadOnlyList<MemberId>? memberIds, CancellationToken cancellationToken)
    {
        AvailabilityRequests.Add(memberIds);
        PoolAvailability full = availability ?? new PoolAvailability([], []);
        if (memberIds is null)
        {
            return ValueTask.FromResult(full);
        }

        return ValueTask.FromResult(new PoolAvailability([.. full.Members.Where(member => memberIds.Contains(member.MemberId))], full.AliasGroups));
    }
}
