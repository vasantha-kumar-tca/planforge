namespace ReqMapper.Agents.Abstractions.SwapSuggestions;

/// <summary>The technology a blueprint layer has.</summary>
/// <param name="Layer">The layer name.</param>
/// <param name="Technology">The technology chosen for it.</param>
public sealed record BlueprintLayerChoice(string Layer, string Technology);
