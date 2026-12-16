using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>A host pool source that is down: every read throws, like a database that cannot be reached.</summary>
internal sealed class ThrowingResourcePoolSource : IResourcePoolSource
{
    public ValueTask<PoolSkillSnapshot> GetSkillSnapshotAsync(IReadOnlyList<MemberId>? memberIds, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The pool cannot be read.");

    public ValueTask<PoolAvailability> GetAvailabilityAsync(IReadOnlyList<MemberId>? memberIds, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The pool cannot be read.");
}
