namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The user approved the blueprint, with any swaps applied. The run goes on with the tasks and the allocation.</summary>
/// <param name="Blueprint">The approved blueprint.</param>
public sealed record BlueprintApproved(TechBlueprint Blueprint) : PlanningUpdate;
