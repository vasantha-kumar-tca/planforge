namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>A replacement, by the user, of the technology chosen for one layer.</summary>
/// <param name="Layer">The layer to change; it must exist in the blueprint.</param>
/// <param name="Technology">The technology the user wants.</param>
/// <param name="SkillName">The skill a person needs for it.</param>
/// <param name="MandatedSwapConfirmed">Whether the user confirmed swapping away a mandated technology.</param>
public sealed record ChoiceSwap(string Layer, string Technology, string SkillName, bool MandatedSwapConfirmed);
