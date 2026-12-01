namespace ReqMapper.Application.Planning.DecideBlueprint;

/// <summary>A replacement of the technology of one layer.</summary>
public sealed record BlueprintSwapInput(string Layer, string Technology, string SkillName, bool MandatedSwapConfirmed);
