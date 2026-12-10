namespace ReqMapper.Domain.ResourcePool;

/// <summary>One skill as received from the outside, before any rule has run.</summary>
public sealed record SkillEntry(string Name, int Proficiency, int? YearsOfExperience = null);
