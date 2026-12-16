namespace PlanForge.Agents.Abstractions.SwapSuggestions;

/// <summary>An alternative that passed the library's checks, with the pool's count for its skill.</summary>
/// <param name="Technology">The technology.</param>
/// <param name="SkillName">The skill a person needs for it.</param>
/// <param name="Reason">Why it could replace the current choice.</param>
/// <param name="PoolHolderCount">How many pool members hold the skill, counted by C# and never by the model; may be 0.</param>
public sealed record SuggestedSwap(string Technology, string SkillName, string Reason, int PoolHolderCount);
