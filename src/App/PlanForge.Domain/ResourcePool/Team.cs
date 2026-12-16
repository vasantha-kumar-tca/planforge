using PlanForge.Domain.Ownership;

namespace PlanForge.Domain.ResourcePool;

/// <summary>
/// A named group of pool members. The aggregate root of its own table: membership is not kept
/// here but on <see cref="TeamMember.TeamId"/>, so a member is in zero or one team by construction
/// (ADR 0060).
/// </summary>
public sealed class Team
{
    private Team(TeamId id, UserId ownerId, TeamName name)
    {
        Id = id;
        OwnerId = ownerId;
        Name = name;
    }

    // EF Core needs this constructor and then fills every property. The values are never read before that.
    private Team()
    {
        Name = null!;
    }

    public TeamId Id { get; }

    /// <summary>The owner. Set once at creation and never changed (ADR 0012).</summary>
    public UserId OwnerId { get; }

    public TeamName Name { get; private set; }

    public static Team Create(UserId ownerId, TeamName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (ownerId == default)
        {
            throw new ArgumentException("A team needs an owner.", nameof(ownerId));
        }

        return new Team(TeamId.New(), ownerId, name);
    }

    public void Rename(TeamName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
    }
}
