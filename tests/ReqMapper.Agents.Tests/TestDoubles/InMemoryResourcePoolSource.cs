using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Tests.TestDoubles;

/// <summary>A host pool source for tests: always the same snapshot, and a count of how often it was read.</summary>
internal sealed class InMemoryResourcePoolSource(PoolSkillSnapshot snapshot) : IResourcePoolSource
{
    public int Reads { get; private set; }

    public ValueTask<PoolSkillSnapshot> GetSkillSnapshotAsync(CancellationToken cancellationToken)
    {
        Reads++;

        return ValueTask.FromResult(snapshot);
    }
}
