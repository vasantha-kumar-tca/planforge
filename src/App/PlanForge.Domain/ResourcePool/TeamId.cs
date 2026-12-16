namespace PlanForge.Domain.ResourcePool;

/// <summary>The identity of a team.</summary>
public readonly record struct TeamId
{
    public TeamId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A team ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>A new ID. Version 7 GUIDs sort by creation time, which keeps database indexes compact.</summary>
    public static TeamId New() => new(Guid.CreateVersion7());
}
