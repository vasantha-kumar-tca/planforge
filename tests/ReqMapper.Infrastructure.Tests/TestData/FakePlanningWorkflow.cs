using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Infrastructure.Tests.TestData;

/// <summary>
/// A planning workflow that replays the updates a test gives it and remembers how it was called.
/// It stands in for the LLM-backed workflow, which tests never run.
/// </summary>
internal sealed class FakePlanningWorkflow : IPlanningWorkflow
{
    private readonly List<StartPlanning> _started = [];
    private readonly List<ResumePlanning> _resumed = [];
    private readonly List<(ResumePlanning Request, BlueprintDecision Decision)> _decided = [];
    private readonly List<ResumePlanning> _retried = [];

    public IReadOnlyList<PlanningUpdate> Updates { get; set; } = [];

    public int TopologyVersion { get; set; } = 1;

    public IReadOnlyList<StartPlanning> Started => _started;

    public IReadOnlyList<ResumePlanning> Resumed => _resumed;

    public IReadOnlyList<(ResumePlanning Request, BlueprintDecision Decision)> Decided => _decided;

    public IReadOnlyList<ResumePlanning> Retried => _retried;

    public IAsyncEnumerable<PlanningUpdate> StartAsync(StartPlanning request, CancellationToken cancellationToken)
    {
        _started.Add(request);
        return ReplayAsync(cancellationToken);
    }

    public IAsyncEnumerable<PlanningUpdate> ResumeAfterInterruptionAsync(ResumePlanning request, CancellationToken cancellationToken)
    {
        _resumed.Add(request);
        return ReplayAsync(cancellationToken);
    }

    public IAsyncEnumerable<PlanningUpdate> ResumeWithBlueprintDecisionAsync(
        ResumePlanning request, BlueprintDecision decision, CancellationToken cancellationToken)
    {
        _decided.Add((request, decision));
        return ReplayAsync(cancellationToken);
    }

    public IAsyncEnumerable<PlanningUpdate> RetryFailedRunAsync(ResumePlanning request, CancellationToken cancellationToken)
    {
        _retried.Add(request);
        return ReplayAsync(cancellationToken);
    }

    private async IAsyncEnumerable<PlanningUpdate> ReplayAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (PlanningUpdate update in Updates)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            yield return update;
        }
    }
}
