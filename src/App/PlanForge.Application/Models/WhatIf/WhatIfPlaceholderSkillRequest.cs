namespace PlanForge.Application.Models.WhatIf;

/// <summary>One skill of a placeholder person, as the client sends it back: the skill's name and its level from 1 to 5.</summary>
public sealed record WhatIfPlaceholderSkillRequest(string SkillName, int Proficiency);
