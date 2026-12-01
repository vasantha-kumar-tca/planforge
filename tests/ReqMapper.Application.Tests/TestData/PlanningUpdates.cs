using System.Runtime.CompilerServices;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>Builds the update streams a planning workflow would report, and a digest to finish with.</summary>
internal static class PlanningUpdates
{
    public static RequirementsDigest Digest { get; } = new(
        [new Capability("Invoicing", "Customers receive invoices.", [new EvidenceId(1)])],
        [new TechEvidence("PostgreSQL", TechnologyStance.Mandated, "Use PostgreSQL.", [new EvidenceId(1)])],
        [new Evidence(new EvidenceId(1), "Use PostgreSQL.", new SourceLocation(Guid.Parse("11111111-1111-1111-1111-111111111111"), "spec.md", "Data", 3, 4, null, null))],
        2);

    public static StageProgressed Progress(int done, int total) =>
        new(PlanningStage.Analysing, null, done, total);

    /// <summary>The stream honours the token the consumer passes to <c>WithCancellation</c>.</summary>
    public static IAsyncEnumerable<PlanningUpdate> Stream(IReadOnlyList<PlanningUpdate> updates, Exception? thenThrow = null) =>
        Iterate(updates, thenThrow, default);

    private static async IAsyncEnumerable<PlanningUpdate> Iterate(
        IReadOnlyList<PlanningUpdate> updates, Exception? thenThrow, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (PlanningUpdate update in updates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return update;
        }

        if (thenThrow is not null)
        {
            await Task.Yield();
            throw thenThrow;
        }
    }
}
