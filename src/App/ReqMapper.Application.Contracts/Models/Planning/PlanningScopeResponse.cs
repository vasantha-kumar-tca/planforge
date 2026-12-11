namespace ReqMapper.Application.Contracts.Models.Planning;

/// <summary>
/// Who a run planned for, as it was when the run started (ADR 0060). <paramref name="Mode"/> is
/// <c>EntirePool</c>, <c>Teams</c> or <c>BestTechnology</c>; the team names are empty unless <c>Teams</c>.
/// </summary>
public sealed record PlanningScopeResponse(string Mode, IReadOnlyList<string> TeamNames);
