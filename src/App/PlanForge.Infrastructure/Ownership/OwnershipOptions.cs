namespace PlanForge.Infrastructure.Ownership;

/// <summary>
/// The owner of all data while the app has one user (ADR 0012). Bound from <c>Ownership</c>.
/// </summary>
public sealed class OwnershipOptions
{
    public const string SectionName = "Ownership";

    public Guid BuiltInUserId { get; init; }
}
