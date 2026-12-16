using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Infrastructure.Persistence.Seeding;

/// <summary>Adds the <see cref="SampleTeam"/> for the current owner, unless the owner already has members.</summary>
public sealed class SampleTeamSeeder(
    ITeamMemberRepository repository,
    ICurrentUser currentUser,
    WeeklyCapacityPolicy capacityPolicy,
    ExperiencePolicy experiencePolicy)
{
    /// <returns>How many members were added.</returns>
    public async Task<int> SeedAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<TeamMember> existing = await repository.ListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            return 0;
        }

        IReadOnlyList<TeamMemberProfile> profiles = SampleTeam.CreateProfiles(capacityPolicy, experiencePolicy);
        foreach (TeamMemberProfile profile in profiles)
        {
            repository.Add(TeamMember.Create(currentUser.Id, profile));
        }

        await repository.SaveChangesAsync(cancellationToken);
        return profiles.Count;
    }
}
