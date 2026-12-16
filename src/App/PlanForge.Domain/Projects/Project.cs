using PlanForge.Domain.Ownership;

namespace PlanForge.Domain.Projects;

/// <summary>
/// A planning project: a name and a duration in whole weeks. The aggregate root. Its requirements
/// documents are separate aggregates that refer to it by <see cref="ProjectId"/>.
/// It cannot be built or changed without valid <see cref="ProjectDetails"/>.
/// </summary>
public sealed class Project
{
    private Project(ProjectId id, UserId ownerId, ProjectDetails details, DateTimeOffset now)
    {
        Id = id;
        OwnerId = ownerId;
        Name = details.Name;
        DurationWeeks = details.DurationWeeks;
        CreatedAt = now;
        UpdatedAt = now;
    }

    // EF Core cannot bind the constructor's details parameter to columns, so it needs this
    // constructor and then fills every property. The values are never read before that.
    private Project()
    {
        Name = string.Empty;
    }

    public ProjectId Id { get; }

    /// <summary>The owner. Set once at creation and never changed (ADR 0012).</summary>
    public UserId OwnerId { get; }

    public string Name { get; private set; }

    public int DurationWeeks { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Project Create(UserId ownerId, ProjectDetails details, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);
        if (ownerId == default)
        {
            throw new ArgumentException("A project needs an owner.", nameof(ownerId));
        }

        return new Project(ProjectId.New(), ownerId, details, now);
    }

    /// <summary>Replaces name and duration. The owner and ID stay as they are.</summary>
    public void Update(ProjectDetails details, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);

        Name = details.Name;
        DurationWeeks = details.DurationWeeks;
        UpdatedAt = now;
    }
}
