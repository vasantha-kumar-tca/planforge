using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using PlanForge.Agents;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Presentation;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Presentation;
using PlanForge.Application.Contracts.Models.BlueprintDiscussion;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.SwapSuggestions;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Contracts.Services.Integrations;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Application.Contracts.Services.Plans;
using PlanForge.Domain.Documents;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Agents;
using PlanForge.Infrastructure.Agents.ExternalTools;
using PlanForge.Infrastructure.Agents.Presentation;
using PlanForge.Infrastructure.BlueprintChat;
using PlanForge.Infrastructure.Documents;
using PlanForge.Infrastructure.Ownership;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Persistence.Repositories;
using PlanForge.Infrastructure.Persistence.Seeding;
using PlanForge.Infrastructure.Planning;
using PlanForge.Infrastructure.Plans;
using PlanForge.Infrastructure.SwapChat;

namespace PlanForge.Infrastructure;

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
            .AddSwapChat()
            .AddBlueprintChat()
            .AddPersistence()
            .AddIngestion()
            .AddPlanningRuns()
            .AddExternalTools(configuration)
            .AddAgentsLibrary()
            .AddDeckExport();

        return services;
    }

    // Off until a server is configured (ADR 0015): then the library keeps its source with no tools. Registered before the
    // library so this adapter, not the library's Null Object, answers for IExternalToolSource.
    private static IServiceCollection AddExternalTools(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ExternalToolsOptions>()
            .BindConfiguration(ExternalToolsOptions.SectionName);

        // The status page always has a reader; with no server it answers NotConfigured.
        services.AddSingleton<ExternalToolsProbeResults>();
        services.AddSingleton<IExternalToolsStatusReader>(provider => provider.GetRequiredService<ExternalToolsProbeResults>());

        bool configured = configuration.GetSection($"{ExternalToolsOptions.SectionName}:{nameof(ExternalToolsOptions.Servers)}").GetChildren().Any();
        if (!configured)
        {
            return services;
        }

        services.AddOptions<ExternalToolsOptions>().ValidateOnStart();
        services.AddSingleton<IValidateOptions<ExternalToolsOptions>, ExternalToolsOptionsValidator>();

        services.AddSingleton<IMcpServerCatalog, McpServerCatalog>();
        services.AddSingleton<IExternalToolSource, McpExternalToolSource>();
        services.AddHostedService<ExternalToolsStartupProbe>();

        return services;
    }

    // The library needs the host's skill-name rule when it starts, so the adapter is registered first.
    // The library itself validates the options on start (ValidateOnStart).
    private static IServiceCollection AddAgentsLibrary(this IServiceCollection services)
    {
        services.AddSingleton<ISkillNameNormaliser, DomainSkillNameNormaliser>();

        services.AddOptions<PlanForgeAgentsOptions>().BindConfiguration(PlanForgeAgentsOptions.SectionName);

        return services.AddPlanForgeAgents();
    }

    // The null object goes first and the add-on is added after it, so the add-on answers for IDeckGenerator. Its agent takes the
    // keyed client under Llm:Agents:Presentation, or the default client; with neither the deck uses fixed wording.
    private static IServiceCollection AddDeckExport(this IServiceCollection services)
    {
        services.TryAddSingleton<IDeckGenerator, DeckExportNotInstalled>();

        return services.AddPlanForgePresentation();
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

        services.AddSingleton(provider =>
        {
            PlanningPolicyOptions policy = provider.GetRequiredService<IOptions<PlanningPolicyOptions>>().Value;
            return new ExperiencePolicy(policy.MaximumYearsOfExperience);
        });

        services.AddSingleton(provider =>
        {
            PlanningPolicyOptions policy = provider.GetRequiredService<IOptions<PlanningPolicyOptions>>().Value;
            return new RiskPolicy(policy.OverloadThresholdPercent, policy.BottleneckMinimumDependants);
        });

        return services;
    }

    private static IServiceCollection AddSwapChat(this IServiceCollection services)
    {
        services.AddOptions<SwapChatOptions>()
            .BindConfiguration(SwapChatOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SwapChatOptions>, SwapChatOptionsValidator>();

        services.AddSingleton(provider =>
        {
            SwapChatOptions chat = provider.GetRequiredService<IOptions<SwapChatOptions>>().Value;
            return new SwapChatLimits(chat.MaxTurns, chat.MaxMessageCharacters);
        });

        return services;
    }

    private static IServiceCollection AddBlueprintChat(this IServiceCollection services)
    {
        services.AddOptions<BlueprintChatOptions>()
            .BindConfiguration(BlueprintChatOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<BlueprintChatOptions>, BlueprintChatOptionsValidator>();

        services.AddSingleton(provider =>
        {
            BlueprintChatOptions chat = provider.GetRequiredService<IOptions<BlueprintChatOptions>>().Value;
            return new BlueprintChatLimits(chat.MaxTurns, chat.MaxMessageCharacters);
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

        services.AddOptions<DocumentPreviewOptions>()
            .BindConfiguration(DocumentPreviewOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<DocumentPreviewOptions>, DocumentPreviewOptionsValidator>();
        services.AddSingleton(provider =>
        {
            DocumentPreviewOptions options = provider.GetRequiredService<IOptions<DocumentPreviewOptions>>().Value;
            return new DocumentPreviewLimits(options.MaxWordBlocks, options.MaxTextCharacters);
        });
        services.AddSingleton<IWordPreviewReader, OpenXmlWordPreviewReader>();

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

    private static IServiceCollection AddPlanningRuns(this IServiceCollection services)
    {
        services.AddOptions<PlanningRunsOptions>()
            .BindConfiguration(PlanningRunsOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PlanningRunsOptions>, PlanningRunsOptionsValidator>();

        // The parallelism is the library's setting; the use cases get it with the resume limit in one value.
        services.AddSingleton(provider => new PlanningRunSettings(
            provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>().Value.MapParallelism,
            provider.GetRequiredService<IOptions<PlanningRunsOptions>>().Value.MaxResumeAttempts));

        services.AddOptions<AllocationOptions>()
            .BindConfiguration(AllocationOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AllocationOptions>, AllocationOptionsValidator>();

        // The run captures the policy when it starts; the use cases get it as the library's own record.
        services.AddSingleton(provider =>
        {
            AllocationOptions options = provider.GetRequiredService<IOptions<AllocationOptions>>().Value;
            return new AllocationPolicy(options.CapacityCeiling, options.MinimumSplitHours, options.MaxTaskHours);
        });

        // The adapters are scoped: they read the current owner, which a job assigns in its own scope.
        services.AddScoped<IRequirementsDocumentSource, EfRequirementsDocumentSource>();
        services.AddScoped<IPlanningCheckpointStore, EfPlanningCheckpointStore>();
        services.AddScoped<IResourcePoolSource, EfResourcePoolSource>();
        services.AddScoped<ISkillAliasSource, EfSkillAliasSource>();

        services.AddSingleton<PlanningProgressHub>();
        services.AddSingleton<IPlanningProgressPublisher>(provider => provider.GetRequiredService<PlanningProgressHub>());
        services.AddSingleton<IPlanningProgressFeed>(provider => provider.GetRequiredService<PlanningProgressHub>());

        services.AddSingleton<CommentaryTextHub>();
        services.AddSingleton<ICommentaryTextPublisher>(provider => provider.GetRequiredService<CommentaryTextHub>());
        services.AddSingleton<ICommentaryTextFeed>(provider => provider.GetRequiredService<CommentaryTextHub>());

        // One instance serves both: the port for the use cases, the class itself for the worker's reading.
        services.AddSingleton<ChannelPlanningJobScheduler>();
        services.AddSingleton<IPlanningJobScheduler>(provider => provider.GetRequiredService<ChannelPlanningJobScheduler>());

        services.AddScoped<PlanningRecoveryQueries>();

        // After the ingestion services: documents are recovered first, then runs (ADR 0026).
        services.AddHostedService<PlanningRecoveryService>();
        services.AddHostedService<PlanningJobWorker>();

        return services;
    }

    private static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.AddOptions<PersistenceOptions>()
            .BindConfiguration(PersistenceOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PersistenceOptions>, PersistenceOptionsValidator>();

        services.AddDbContext<PlanForgeDbContext>(ConfigureDatabase);

        // Scoped, because the context needs the scoped current user. The planning adapters create a short-lived
        // context per call so they never share a context with the run's consumer, which writes at the same time.
        services.AddDbContextFactory<PlanForgeDbContext>(ConfigureDatabase, ServiceLifetime.Scoped);

        services.AddScoped<ITeamMemberRepository, TeamMemberRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<ISkillAliasGroupRepository, SkillAliasGroupRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<IRequirementsDocumentRepository, RequirementsDocumentRepository>();
        services.AddScoped<IDocumentChunkStore, DocumentChunkStore>();
        services.AddScoped<IPlanningRunRepository, PlanningRunRepository>();
        services.AddScoped<IPlanVersionRepository, PlanVersionRepository>();
        services.AddScoped<SampleTeamSeeder>();
        services.AddHostedService<DatabaseInitializer>();

        return services;
    }

    private static void ConfigureDatabase(IServiceProvider provider, DbContextOptionsBuilder builder)
    {
        string connectionString = provider.GetRequiredService<IOptions<PersistenceOptions>>().Value.ConnectionString;

        // No retrying execution strategy: an unreachable database must fail fast (D14).
        builder.UseNpgsql(connectionString);
    }
}
