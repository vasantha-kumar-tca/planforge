using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Application.Contracts.Models.Plans;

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
