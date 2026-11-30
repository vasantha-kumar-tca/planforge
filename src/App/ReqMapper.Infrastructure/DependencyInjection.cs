using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ReqMapper.Agents;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Application.Documents;
using ReqMapper.Application.Documents.Chunking;
using ReqMapper.Application.Ownership;
using ReqMapper.Application.Projects;
using ReqMapper.Application.ResourcePool;
using ReqMapper.Application.SkillAliases;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Agents;
using ReqMapper.Infrastructure.Documents;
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
            .AddIngestion()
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

        // Scoped: a background job assigns the owner of its work in its own scope (ADR 0026);
        // everywhere else the built-in user answers.
        services.AddScoped<SingleUserCurrentUser>();
        services.AddScoped<JobCurrentUser>();
        services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<JobCurrentUser>());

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

    private static IServiceCollection AddIngestion(this IServiceCollection services)
    {
        services.AddOptions<IngestionOptions>()
            .BindConfiguration(IngestionOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<IngestionOptions>, IngestionOptionsValidator>();

        services.AddSingleton(provider =>
        {
            IngestionOptions options = provider.GetRequiredService<IOptions<IngestionOptions>>().Value;
            return new IngestionPolicy(options.MaxFileBytes, options.MaxChunksPerDocument, options.MaxProcessingAttempts);
        });
        services.AddSingleton(provider =>
        {
            IngestionOptions options = provider.GetRequiredService<IOptions<IngestionOptions>>().Value;
            return new ChunkingSettings(options.ChunkCharacterBudget, options.ChunkOverlapCharacters);
        });
        services.AddSingleton(provider =>
        {
            IngestionOptions options = provider.GetRequiredService<IOptions<IngestionOptions>>().Value;
            return new PackageLimits(options.MaxPackageEntries, options.MaxPackagePartBytes, options.MaxPackageElementCharacters);
        });

        // One instance serves both: the port for the use cases, the class itself for startup recovery's file listing.
        services.AddSingleton<LocalDocumentFileStore>();
        services.AddSingleton<IDocumentFileStore>(provider => provider.GetRequiredService<LocalDocumentFileStore>());

        services.AddSingleton<IDocumentTextExtractor, PlainTextExtractor>();
        services.AddSingleton<IDocumentTextExtractor, MarkdownExtractor>();
        services.AddSingleton<IDocumentTextExtractor, PdfTextExtractor>();
        services.AddSingleton<IDocumentTextExtractor, WordDocumentExtractor>();
        services.AddSingleton<IDocumentTextExtractor, PowerPointExtractor>();

        services.AddSingleton<ChannelIngestionJobScheduler>();
        services.AddSingleton<IIngestionJobScheduler>(provider => provider.GetRequiredService<ChannelIngestionJobScheduler>());
        services.AddSingleton<IngestionProgressHub>();
        services.AddSingleton<IIngestionProgressPublisher>(provider => provider.GetRequiredService<IngestionProgressHub>());
        services.AddSingleton<IIngestionProgressFeed>(provider => provider.GetRequiredService<IngestionProgressHub>());
        services.AddSingleton<ActiveIngestionJobs>();
        services.AddSingleton<IIngestionCancellation>(provider => provider.GetRequiredService<ActiveIngestionJobs>());

        services.AddScoped<IngestionRecoveryQueries>();

        // After DatabaseInitializer (AddPersistence runs first): migrate, then recover, then work (ADR 0026).
        services.AddHostedService<IngestionRecoveryService>();
        services.AddHostedService<IngestionWorker>();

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
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<IRequirementsDocumentRepository, RequirementsDocumentRepository>();
        services.AddScoped<IDocumentChunkStore, DocumentChunkStore>();
        services.AddScoped<SampleTeamSeeder>();
        services.AddHostedService<DatabaseInitializer>();

        return services;
    }
}
