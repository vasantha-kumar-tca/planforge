namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The run failed. It is the last update of the stream.</summary>
/// <param name="Stage">The step that failed.</param>
/// <param name="Code">The reason, for the host to branch on.</param>
/// <param name="Message">A message a person can read.</param>
public sealed record RunFailed(PlanningStage Stage, FailureCode Code, string Message) : PlanningUpdate;
