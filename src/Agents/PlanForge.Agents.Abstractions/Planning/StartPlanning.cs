using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>Asks the workflow to start a run.</summary>
/// <param name="RunId">The run's identifier.</param>
/// <param name="Project">The project and the documents to read.</param>
/// <param name="ProjectWeeks">The project's length in weeks.</param>
/// <param name="MapParallelism">How many chunks may be analysed at the same time. It is fixed for the run.</param>
/// <param name="Policy">The limits the allocator works within.</param>
/// <param name="Scope">The part of the pool the run reads and how the architect treats its skills. It is fixed for the run.</param>
public sealed record StartPlanning(
    PlanningRunId RunId,
    ProjectRef Project,
    int ProjectWeeks,
    int MapParallelism,
    AllocationPolicy Policy,
    PlanningPoolScope Scope);
