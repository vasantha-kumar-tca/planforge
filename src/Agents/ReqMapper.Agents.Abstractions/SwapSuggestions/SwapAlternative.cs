namespace ReqMapper.Agents.Abstractions.SwapSuggestions;

/// <summary>An alternative technology as shown to the model in an earlier turn.</summary>
/// <param name="Technology">The technology.</param>
/// <param name="SkillName">The skill a person needs for it.</param>
/// <param name="Reason">Why it could replace the current choice.</param>
public sealed record SwapAlternative(string Technology, string SkillName, string Reason);
