namespace PlanForge.Domain.Planning;

/// <summary>The identity of a planning run.</summary>
public readonly record struct PlanningRunId
{
    public PlanningRunId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A planning run ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>A new ID. Version 7 GUIDs sort by creation time, which keeps database indexes compact.</summary>
    public static PlanningRunId New() => new(Guid.CreateVersion7());
}
