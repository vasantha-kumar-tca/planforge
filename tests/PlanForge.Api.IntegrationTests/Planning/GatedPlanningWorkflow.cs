using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Streaming;

namespace PlanForge.Api.IntegrationTests.Planning;

/// <summary>
/// A planning workflow for API tests: it reports nothing until the test calls <see cref="Release"/>. A started,
/// resumed or retried run then reports a finished analysis and a proposed blueprint, which pauses it for the
/// review; a blueprint decision reports the blueprint approved and then a proposed plan. A run named in <see cref="FailRun"/> reports a
/// failure once instead. The failure is tied to the run, because runs that earlier tests left Running are resumed by
/// every new host and must not take it. A run therefore stays Running for as long as the test needs, and no LLM is
/// involved. A test that needs people in the plan passes its own proposal, such as <see cref="ProposalWith"/>; the default
/// proposal has an empty pool.
/// </summary>
internal sealed class GatedPlanningWorkflow(PlanProposal? proposal = null) : IPlanningWorkflow
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentDictionary<PlanningRunId, FailureCode> _failures = new();

    public int TopologyVersion => 1;

    public static RequirementsDigest Digest { get; } = new(
        [new Capability("Invoicing", "Customers receive invoices.", [new EvidenceId(1)])],
        [new TechEvidence("PostgreSQL", TechnologyStance.Mandated, "Use PostgreSQL.", [new EvidenceId(1)])],
        [new Evidence(new EvidenceId(1), "Use PostgreSQL.", new SourceLocation(Guid.NewGuid(), "spec.md", "Data", 3, 4, 2, null))],
        1);

    public static TechBlueprint Blueprint { get; } = new(
    [
        new TechChoice("Database", "PostgreSQL", "PostgreSQL", "POSTGRESQL", OriginTag.Mandated, 2, false, "The documents require it.", Digest.Evidence, null) { Kind = ContainerKind.Database },
        new TechChoice("Backend", "ASP.NET Core", "C#", "C#", OriginTag.PoolAligned, 3, false, "The team knows C#.", [], null) { Kind = ContainerKind.Api },
    ]);

    public static PlanProposal Proposal { get; } = new(
        Blueprint,
        [new PlanEpic("E1", "Invoicing", null)],
        [new PlanStory("S1.1", "E1", "Invoices", null)],
        [new PlanTask("T1", "S1.1", "Build invoices", "Backend", "C#", "C#", 3, 20m, [])],
        new AllocationResult([], [new UnassignedTask("T1", UnassignedReason.NoQualifiedMember)], [], []),
        new PoolAvailability([], []),
        new AllocationPolicy(0.8m, 4m, 400m),
        9);

    /// <summary>The default plan with one qualified member in the pool, who holds task T1.</summary>
    public static PlanProposal ProposalWith(Guid memberId)
    {
        var member = new MemberId(memberId);
        return Proposal with
        {
            Allocation = new AllocationResult(
                [new Assignment("T1", member, 20m)],
                [],
                [new MemberLoad(member, 256m, 20m)],
                [new StoryOwner("S1.1", member, 20m)]),
            Pool = new PoolAvailability([new MemberAvailability(member, [new SkillLevel("C#", 5)], 40m, 0m)], []),
        };
    }

    /// <summary>The decisions the workflow was given, in order.</summary>
    public List<BlueprintDecision> Decisions { get; } = [];

    /// <summary>When set, the blueprint offered for review instead of the default one, for example one with a system context.</summary>
    public TechBlueprint? ReviewBlueprint { get; init; }

    /// <summary>When set, the architect writes one line of draft text while it designs the blueprint.</summary>
    public bool WritesDraftText { get; init; }

    /// <summary>When set, the architect makes one external call while it designs the blueprint, shown as a running line and then done.</summary>
    public bool MakesExternalCall { get; init; }

    public bool AsksForClarification { get; init; }

    public void Release() => _gate.TrySetResult();

    /// <summary>Makes the next pass of the run past the gate report this failure, once.</summary>
    public void FailRun(string runId, FailureCode code) => _failures[new PlanningRunId(Guid.Parse(runId))] = code;

    public IAsyncEnumerable<PlanningUpdate> StartAsync(StartPlanning request, CancellationToken cancellationToken) =>
        AnalyseAsync(request.RunId, cancellationToken);

    public IAsyncEnumerable<PlanningUpdate> ResumeAfterInterruptionAsync(ResumePlanning request, CancellationToken cancellationToken) =>
        AnalyseAsync(request.RunId, cancellationToken);

    public IAsyncEnumerable<PlanningUpdate> ResumeWithBlueprintDecisionAsync(
        ResumePlanning request, BlueprintDecision decision, CancellationToken cancellationToken)
    {
        Decisions.Add(decision);
        return ApproveAsync(cancellationToken);
    }

    public IAsyncEnumerable<PlanningUpdate> RetryFailedRunAsync(ResumePlanning request, CancellationToken cancellationToken) =>
        AnalyseAsync(request.RunId, cancellationToken);

    private async IAsyncEnumerable<PlanningUpdate> AnalyseAsync(PlanningRunId runId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await _gate.Task.WaitAsync(cancellationToken);
        if (AsksForClarification)
        {
            yield return new ClarificationRequested("A story about heartbreak.", ["Which system should be built?", "Who will use it?"])
            {
                Reason = ClarificationReason.DifferentProducts,
            };
            yield break;
        }

        if (_failures.TryRemove(runId, out FailureCode code))
        {
            yield return new RunFailed(PlanningStage.Analysing, code, "The analysis failed.");
            yield break;
        }

        yield return new StageProgressed(PlanningStage.Analysing, "RequirementsAnalyst", 1, 1);
        yield return new RequirementsAnalysed(Digest);
        yield return new StageProgressed(PlanningStage.DesigningBlueprint, "SolutionArchitect", 0, 1);
        if (WritesDraftText)
        {
            yield return new AgentTextWritten(PlanningStage.DesigningBlueprint, new AgentTextUpdate("SolutionArchitect", 1, 2, "Use PostgreSQL"));
        }

        if (MakesExternalCall)
        {
            yield return new ExternalToolCalled(PlanningStage.DesigningBlueprint, new ExternalToolCallUpdate("SolutionArchitect", "Learn", "Learn_microsoft_docs_search", 1, ExternalCallStatus.Running, null, "azure queue storage"));
            yield return new ExternalToolCalled(PlanningStage.DesigningBlueprint, new ExternalToolCallUpdate("SolutionArchitect", "Learn", "Learn_microsoft_docs_search", 1, ExternalCallStatus.Done, null, "azure queue storage"));
        }

        yield return new BlueprintAwaitingReview(ReviewBlueprint ?? Blueprint);
    }

    private async IAsyncEnumerable<PlanningUpdate> ApproveAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await _gate.Task.WaitAsync(cancellationToken);
        yield return new StageProgressed(PlanningStage.ApplyingDecision, null, 0, 1);
        yield return new BlueprintApproved(Blueprint);
        yield return new StageProgressed(PlanningStage.AllocatingCapacity, null, 0, 1);
        yield return new PlanProposed(proposal ?? Proposal);
    }
}
