using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>A plan task with what the allocation did with it: its status, its assignments and the reason it has none.</summary>
public sealed record ClassifiedTask(
    PlanTask Task,
    PlanTaskStatus Status,
    IReadOnlyList<Assignment> Assignments,
    UnassignedReason? UnassignedReason);
