namespace ReqMapper.Domain.Planning;

/// <summary>The identity of a plan version.</summary>
public readonly record struct PlanVersionId
{
    public PlanVersionId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A plan version ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>A new ID. Version 7 GUIDs sort by creation time, which keeps database indexes compact.</summary>
    public static PlanVersionId New() => new(Guid.CreateVersion7());
}
