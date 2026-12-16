namespace PlanForge.Domain.SkillAliases;

/// <summary>The identity of a skill alias group.</summary>
public readonly record struct SkillAliasGroupId
{
    public SkillAliasGroupId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A skill alias group ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>A new ID. Version 7 GUIDs sort by creation time, which keeps database indexes compact.</summary>
    public static SkillAliasGroupId New() => new(Guid.CreateVersion7());
}
