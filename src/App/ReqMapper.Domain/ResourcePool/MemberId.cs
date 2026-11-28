namespace ReqMapper.Domain.ResourcePool;

/// <summary>The identity of a team member.</summary>
public readonly record struct MemberId
{
    public MemberId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A member ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>A new ID. Version 7 GUIDs sort by creation time, which keeps database indexes compact.</summary>
    public static MemberId New() => new(Guid.CreateVersion7());
}
