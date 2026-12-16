namespace PlanForge.Domain.Ownership;

/// <summary>The owner of a record. Every owned record carries one (ADR 0012).</summary>
public readonly record struct UserId
{
    public UserId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A user ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }
}
