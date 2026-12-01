namespace ReqMapper.Application.Planning.DecideBlueprint;

/// <summary>Approves the blueprint of a run, with any swaps the user made (at most one per layer).</summary>
public sealed record DecideBlueprintCommand(Guid ProjectId, Guid RunId, IReadOnlyList<BlueprintSwapInput> Swaps);
