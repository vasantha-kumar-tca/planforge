namespace ReqMapper.Application.Models.BlueprintDiscussion;

/// <summary>A change the assistant proposed in an earlier turn, replayed as context only.</summary>
public sealed record BlueprintChangeInput(string Layer, string Technology, string SkillName, string Reason);
