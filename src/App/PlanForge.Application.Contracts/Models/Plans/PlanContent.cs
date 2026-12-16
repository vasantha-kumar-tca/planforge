using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;

namespace PlanForge.Application.Contracts.Models.Plans;

/// <summary>
/// Everything a plan version needs to be shown and to be recomputed without the model: the approved blueprint, the epics,
/// stories and tasks, the allocation, and the inputs the allocation was made from (the pool as it was, the policy and the
/// project's weeks). It is stored beside the version, as JSON, like <see cref="Planning.StoredBlueprint"/>.
/// The pool and the policy are kept so that an edit months later recomputes from the same inputs, whatever the
/// team or the configuration look like by then.
/// </summary>
public sealed record PlanContent(
    TechBlueprint Blueprint,
    IReadOnlyList<PlanEpic> Epics,
    IReadOnlyList<PlanStory> Stories,
    IReadOnlyList<PlanTask> Tasks,
    AllocationResult Allocation,
    PoolAvailability Pool,
    AllocationPolicy Policy,
    int ProjectWeeks)
{
    /// <summary>
    /// The tasks the user pinned to a person, carried from version to version. An init property rather than a
    /// constructor parameter so that content stored before pins existed reads as no pins.
    /// </summary>
    public IReadOnlyList<TaskPin> Pins { get; init; } = [];

    /// <summary>
    /// The placeholder people a What-If change added to this version (and its descendants). An init property so that
    /// content stored before What-If existed reads as no placeholders.
    /// </summary>
    public IReadOnlyList<PlanPlaceholder> Placeholders { get; init; } = [];

    /// <summary>
    /// The risk thresholds this version was analysed with, frozen like the allocation policy. An init property so that
    /// content stored before the risk review reads as <see langword="null"/>, which falls back to the configured policy.
    /// </summary>
    public RiskPolicy? RiskPolicy { get; init; }

    /// <summary>What the allocator was given to produce <see cref="Allocation"/>: the tasks, the stored pool and policy, the weeks and the pins.</summary>
    public AllocationRequest ToAllocationRequest() => new(Tasks, Pool, Policy, ProjectWeeks, Pins);

    /// <summary>The content of version 1: what the planning workflow proposed.</summary>
    public static PlanContent From(PlanProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        return new PlanContent(
            proposal.Blueprint,
            proposal.Epics,
            proposal.Stories,
            proposal.Tasks,
            proposal.Allocation,
            proposal.Pool,
            proposal.Policy,
            proposal.ProjectWeeks);
    }
}
