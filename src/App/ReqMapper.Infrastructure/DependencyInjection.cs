using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ReqMapper.Agents;
using ReqMapper.Application.Ownership;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Application.ResourcePool;
using ReqMapper.Application.SkillAliases;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Agents;
using ReqMapper.Infrastructure.Ownership;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Infrastructure.Persistence.Seeding;
using ReqMapper.Infrastructure.Planning;

namespace ReqMapper.Infrastructure;

/// <summary>
/// Registers the infrastructure layer: persistence, the LLM provider, and the adapters
/// that connect the reusable agents library to this application.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);

        services
            .AddOwnership()
            .AddPlanningPolicy()
            .AddPersistence()
            .AddAgentsLibrary();

        return services;
    }

    // The library needs the host's skill-name rule when it starts, so the adapter is registered first.
    // The library itself validates the options on start (ValidateOnStart).
    private static IServiceCollection AddAgentsLibrary(this IServiceCollection services)
    {
        services.AddSingleton<ISkillNameNormaliser, DomainSkillNameNormaliser>();

        services.AddOptions<ReqMapperAgentsOptions>().BindConfiguration(ReqMapperAgentsOptions.SectionName);

        return services.AddReqMapperAgents();
    }

    private static IServiceCollection AddOwnership(this IServiceCollection services)
    {
        services.AddOptions<OwnershipOptions>()
            .BindConfiguration(OwnershipOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<OwnershipOptions>, OwnershipOptionsValidator>();

        services.AddSingleton<ICurrentUser, SingleUserCurrentUser>();

        return services;
    }

    private static IServiceCollection AddPlanningPolicy(this IServiceCollection services)
    {
        services.AddOptions<PlanningPolicyOptions>()
            .BindConfiguration(PlanningPolicyOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PlanningPolicyOptions>, PlanningPolicyOptionsValidator>();

        services.AddSingleton(provider =>
        {
            PlanningPolicyOptions policy = provider.GetRequiredService<IOptions<PlanningPolicyOptions>>().Value;
            return new WeeklyCapacityPolicy(policy.DefaultWeeklyCapacityHours, policy.MaximumWeeklyCapacityHours);
        });

        return services;
    }

    private static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.AddOptions<PersistenceOptions>()
            .BindConfiguration(PersistenceOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PersistenceOptions>, PersistenceOptionsValidator>();

        services.AddDbContext<ReqMapperDbContext>((provider, builder) =>
        {
            string connectionString = provider.GetRequiredService<IOptions<PersistenceOptions>>().Value.ConnectionString;

            // No retrying execution strategy: an unreachable database must fail fast (D14).
            builder.UseNpgsql(connectionString);
        });

        services.AddScoped<ITeamMemberRepository, TeamMemberRepository>();
        services.AddScoped<ISkillAliasGroupRepository, SkillAliasGroupRepository>();
        services.AddScoped<SampleTeamSeeder>();
        services.AddHostedService<DatabaseInitializer>();

        return services;
    }
}
