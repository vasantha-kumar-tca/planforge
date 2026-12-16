namespace PlanForge.Domain.Documents;

/// <summary>The identity of a requirements document. It also names the stored file.</summary>
public readonly record struct DocumentId
{
    public DocumentId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A document ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>A new ID. Version 7 GUIDs sort by creation time, which keeps database indexes compact.</summary>
    public static DocumentId New() => new(Guid.CreateVersion7());
}
