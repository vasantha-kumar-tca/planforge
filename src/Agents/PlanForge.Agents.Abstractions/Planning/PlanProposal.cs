using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>The plan the workflow ends with: approved blueprint, epics, stories, tasks and allocation, with what produced them.</summary>
/// <param name="Blueprint">The approved technology blueprint.</param>
/// <param name="Epics">The epics.</param>
/// <param name="Stories">The stories, each in one epic.</param>
/// <param name="Tasks">The technical tasks, each in one story.</param>
/// <param name="Allocation">Who does what.</param>
/// <param name="Pool">The pool availability the allocation used.</param>
/// <param name="Policy">The policy the allocation used.</param>
/// <param name="ProjectWeeks">The project length in weeks.</param>
public sealed record PlanProposal(
    TechBlueprint Blueprint,
    IReadOnlyList<PlanEpic> Epics,
    IReadOnlyList<PlanStory> Stories,
    IReadOnlyList<PlanTask> Tasks,
    AllocationResult Allocation,
    PoolAvailability Pool,
    AllocationPolicy Policy,
    int ProjectWeeks);
