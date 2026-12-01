using System.Runtime.CompilerServices;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Api.IntegrationTests.Planning;

/// <summary>
/// A planning workflow for API tests: it reports no progress until the test calls <see cref="Release"/>,
/// then reports a finished analysis. A run therefore stays Running for as long as the test needs, and no
/// LLM is involved.
/// </summary>
internal sealed class GatedPlanningWorkflow : IPlanningWorkflow
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int TopologyVersion => 1;

    public static RequirementsDigest Digest { get; } = new(
        [new Capability("Invoicing", "Customers receive invoices.", [new EvidenceId(1)])],
        [new TechEvidence("PostgreSQL", TechnologyStance.Mandated, "Use PostgreSQL.", [new EvidenceId(1)])],
        [new Evidence(new EvidenceId(1), "Use PostgreSQL.", new SourceLocation(Guid.NewGuid(), "spec.md", "Data", 3, 4, 2, null))],
        1);

    public void Release() => _gate.TrySetResult();

    public IAsyncEnumerable<PlanningUpdate> StartAsync(StartPlanning request, CancellationToken cancellationToken) =>
        AnalyseAsync(cancellationToken);

    public IAsyncEnumerable<PlanningUpdate> ResumeAfterInterruptionAsync(ResumePlanning request, CancellationToken cancellationToken) =>
        AnalyseAsync(cancellationToken);

    private async IAsyncEnumerable<PlanningUpdate> AnalyseAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await _gate.Task.WaitAsync(cancellationToken);
        yield return new RequirementsAnalysed(Digest);
    }
}
