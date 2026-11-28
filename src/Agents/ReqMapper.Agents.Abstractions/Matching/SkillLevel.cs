namespace ReqMapper.Agents.Abstractions.Matching;

/// <summary>One skill a member holds and how well.</summary>
/// <param name="SkillKey">The normalised skill key (see <see cref="ISkillNameNormaliser"/>).</param>
/// <param name="Proficiency">The member's proficiency in that skill.</param>
public sealed record SkillLevel(string SkillKey, int Proficiency);
