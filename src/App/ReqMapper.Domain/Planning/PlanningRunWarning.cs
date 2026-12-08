namespace ReqMapper.Domain.Planning;

/// <summary>A limitation of one step of a run that finished anyway. A run holds at most one per stage and code.</summary>
/// <param name="Stage">The step that was limited.</param>
/// <param name="Code">What limited it.</param>
public sealed record PlanningRunWarning(PlanningRunStage Stage, PlanningWarningCode Code);
