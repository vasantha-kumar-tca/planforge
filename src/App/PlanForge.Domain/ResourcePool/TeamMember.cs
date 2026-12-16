using PlanForge.Domain.Ownership;

namespace PlanForge.Domain.ResourcePool;

/// <summary>
/// A person in the resource pool. The aggregate root: its skills are reached only through it.
/// It cannot be built or changed without a valid <see cref="TeamMemberProfile"/>, so every rule
/// has already run.
/// </summary>
public sealed class TeamMember
{
    private readonly List<MemberSkill> _skills = [];

    private TeamMember(MemberId id, UserId ownerId, TeamMemberProfile profile)
    {
        Id = id;
        OwnerId = ownerId;
        Name = profile.Name;
        WeeklyCapacity = profile.WeeklyCapacity;
        YearsOfExperience = profile.YearsOfExperience;
        _skills.AddRange(profile.Skills);
    }

    // EF Core cannot bind constructor parameters to complex properties, so it needs this
    // constructor and then fills every property. The values are never read before that.
    private TeamMember()
    {
        Name = string.Empty;
        WeeklyCapacity = null!;
    }

    public MemberId Id { get; }

    /// <summary>The owner. Set once at creation and never changed (ADR 0012).</summary>
    public UserId OwnerId { get; }

    public string Name { get; private set; }

    /// <summary>The team this member belongs to, or <c>null</c> for no team. A member is in at most one team (ADR 0060).</summary>
    public TeamId? TeamId { get; private set; }

    public WeeklyCapacity WeeklyCapacity { get; private set; }

    /// <summary>Total years of experience; <c>null</c> when not recorded.</summary>
    public YearsOfExperience? YearsOfExperience { get; private set; }

    /// <summary>The skills in the order they were entered.</summary>
    public IReadOnlyList<MemberSkill> Skills => _skills;

    public static TeamMember Create(UserId ownerId, TeamMemberProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (ownerId == default)
        {
            throw new ArgumentException("A team member needs an owner.", nameof(ownerId));
        }

        return new TeamMember(MemberId.New(), ownerId, profile);
    }

    /// <summary>Moves the member to a team, or to no team when <paramref name="teamId"/> is <c>null</c>.</summary>
    public void AssignToTeam(TeamId? teamId) => TeamId = teamId;

    /// <summary>Replaces name, capacity, years and skills. The owner and ID stay as they are.</summary>
    public void Update(TeamMemberProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        Name = profile.Name;
        WeeklyCapacity = profile.WeeklyCapacity;
        YearsOfExperience = profile.YearsOfExperience;
        _skills.Clear();
        _skills.AddRange(profile.Skills);
    }
}
