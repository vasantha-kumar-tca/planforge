namespace PlanForge.Application.Models.ResourcePool;

/// <summary>One skill as sent by the client: a free-text name, a proficiency and optional years.</summary>
public sealed record SkillRequest(string Name, int Proficiency, int? YearsOfExperience = null);
