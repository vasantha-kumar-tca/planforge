namespace PlanForge.Agents.Abstractions.SkillAliases;

/// <summary>The skills a suggestion run considers.</summary>
/// <param name="SkillNames">The skill names as the team typed them (display names).</param>
public sealed record AliasSuggestionRequest(IReadOnlyList<string> SkillNames);
