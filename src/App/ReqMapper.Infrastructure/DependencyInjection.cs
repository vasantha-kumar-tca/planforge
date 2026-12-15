using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ReqMapper.Agents;
using ReqMapper.Agents.Abstractions.ExternalTools;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Agents.Presentation;
using ReqMapper.Application.Contracts.Models.BlueprintDiscussion;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Models.SwapSuggestions;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Contracts.Services.Integrations;
using ReqMapper.Application.Contracts.Services.Ownership;
using ReqMapper.Application.Contracts.Services.Planning;
using ReqMapper.Application.Contracts.Services.Plans;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Agents;
using ReqMapper.Infrastructure.Agents.ExternalTools;
using ReqMapper.Infrastructure.Agents.Presentation;
using ReqMapper.Infrastructure.BlueprintChat;
using ReqMapper.Infrastructure.Documents;
using ReqMapper.Infrastructure.Ownership;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Infrastructure.Persistence.Seeding;
using ReqMapper.Infrastructure.Planning;
using ReqMapper.Infrastructure.Plans;
using ReqMapper.Infrastructure.SwapChat;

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

        services.AddOptions<ReqMapperAgentsOptions>().BindConfiguration(ReqMapperAgentsOptions.SectionName);

        return services.AddReqMapperAgents();
    }

    // The null object goes first and the add-on is added after it, so the add-on answers for IDeckGenerator. Its agent takes the
    // keyed client under Llm:Agents:Presentation, or the default client; with neither the deck uses fixed wording.
    private static IServiceCollection AddDeckExport(this IServiceCollection services)
    {
        services.TryAddSingleton<IDeckGenerator, DeckExportNotInstalled>();

        return services.AddReqMapperPresentation();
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
            provider.GetRequiredService<IOptions<ReqMapperAgentsOptions>>().Value.MapParallelism,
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

        services.AddDbContext<ReqMapperDbContext>(ConfigureDatabase);

        // Scoped, because the context needs the scoped current user. The planning adapters create a short-lived
        // context per call so they never share a context with the run's consumer, which writes at the same time.
        services.AddDbContextFactory<ReqMapperDbContext>(ConfigureDatabase, ServiceLifetime.Scoped);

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
