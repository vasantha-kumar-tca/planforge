using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The plan the workflow ends with: approved blueprint, tasks and allocation, with what produced them.</summary>
/// <param name="Blueprint">The approved technology blueprint.</param>
/// <param name="Tasks">The technical tasks.</param>
/// <param name="Allocation">Who does what.</param>
/// <param name="Pool">The pool availability the allocation used.</param>
/// <param name="Policy">The policy the allocation used.</param>
/// <param name="ProjectWeeks">The project length in weeks.</param>
public sealed record PlanProposal(
    TechBlueprint Blueprint,
    IReadOnlyList<PlanTask> Tasks,
    AllocationResult Allocation,
    PoolAvailability Pool,
    AllocationPolicy Policy,
    int ProjectWeeks);
