namespace ReqMapper.Application.Models.BlueprintDiscussion;

/// <summary>A swap the user has made on one layer and not yet approved.</summary>
public sealed record PendingSwapInput(string Layer, string Technology, string SkillName);
