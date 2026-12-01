namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The user approved the blueprint, with any swaps applied. It is the last update of the stream.</summary>
/// <param name="Blueprint">The approved blueprint.</param>
public sealed record BlueprintApproved(TechBlueprint Blueprint) : PlanningUpdate;
