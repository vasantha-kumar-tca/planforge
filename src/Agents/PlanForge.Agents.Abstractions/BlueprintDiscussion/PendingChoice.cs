namespace PlanForge.Agents.Abstractions.BlueprintDiscussion;

/// <summary>A swap the reviewer has not approved yet.</summary>
/// <param name="Technology">The technology the reviewer picked.</param>
/// <param name="SkillName">The skill it needs.</param>
public sealed record PendingChoice(string Technology, string SkillName);
