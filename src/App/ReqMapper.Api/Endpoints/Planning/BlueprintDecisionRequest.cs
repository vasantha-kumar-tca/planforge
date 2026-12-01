namespace ReqMapper.Api.Endpoints.Planning;

/// <summary>The body of the blueprint decision: the user approves, with the swaps made (none means "as proposed").</summary>
internal sealed record BlueprintDecisionRequest(IReadOnlyList<ChoiceSwapRequest>? Swaps);

/// <summary>One technology the user replaced.</summary>
internal sealed record ChoiceSwapRequest(string? Layer, string? Technology, string? SkillName, bool MandatedSwapConfirmed);
