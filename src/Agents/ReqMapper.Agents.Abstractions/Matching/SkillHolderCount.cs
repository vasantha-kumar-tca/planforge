namespace ReqMapper.Agents.Abstractions.Matching;

/// <summary>The number of members who hold one skill.</summary>
/// <param name="SkillKey">The requested skill key.</param>
/// <param name="HolderCount">How many members qualify for it, counting its confirmed group as one skill.</param>
public sealed record SkillHolderCount(string SkillKey, int HolderCount);
