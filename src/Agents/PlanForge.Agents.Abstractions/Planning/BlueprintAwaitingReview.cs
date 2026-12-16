namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>
/// The blueprint is ready and the run waits for the decision of the user. It is the last update of the stream; the run
/// resumes with <see cref="IPlanningWorkflow.ResumeWithBlueprintDecisionAsync"/>.
/// </summary>
/// <param name="Blueprint">The proposed blueprint, verified by C#.</param>
public sealed record BlueprintAwaitingReview(TechBlueprint Blueprint) : PlanningUpdate;
