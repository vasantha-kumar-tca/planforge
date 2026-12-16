namespace PlanForge.Agents.Abstractions.WhatIf;

/// <summary>A skill asked for in the message.</summary>
/// <param name="Skill">The skill name as written.</param>
/// <param name="Seniority">One of <c>junior</c>, <c>mid</c>, <c>senior</c>, or <see langword="null"/> when not said.</param>
/// <param name="Proficiency">A proficiency from 1 to 5 when the message states one, otherwise <see langword="null"/>.</param>
public sealed record ParsedSkill(string Skill, string? Seniority, int? Proficiency);
