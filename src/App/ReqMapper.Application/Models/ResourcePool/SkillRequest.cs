namespace ReqMapper.Application.Models.ResourcePool;

/// <summary>One skill as sent by the client: a free-text name and a proficiency.</summary>
public sealed record SkillRequest(string Name, int Proficiency);
