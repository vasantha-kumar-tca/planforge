namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>
/// Who a run planned for, as it was when the run started (ADR 0060). <paramref name="Mode"/> is
/// <c>EntirePool</c>, <c>Teams</c> or <c>BestTechnology</c>; the team IDs and names, in the same order, are empty unless <c>Teams</c>.
/// </summary>
public sealed record PlanningScopeResponse(string Mode, IReadOnlyList<Guid> TeamIds, IReadOnlyList<string> TeamNames);
