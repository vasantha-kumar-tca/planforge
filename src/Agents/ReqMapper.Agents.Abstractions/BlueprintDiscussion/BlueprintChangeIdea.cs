namespace ReqMapper.Agents.Abstractions.BlueprintDiscussion;

/// <summary>A change the advisor proposed in an earlier turn, as the host replays it.</summary>
/// <param name="Layer">The layer to change.</param>
/// <param name="Technology">The technology proposed for it.</param>
/// <param name="SkillName">The skill it needs.</param>
/// <param name="Reason">Why it was proposed.</param>
public sealed record BlueprintChangeIdea(string Layer, string Technology, string SkillName, string Reason);
