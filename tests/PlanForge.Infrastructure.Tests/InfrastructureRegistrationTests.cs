using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using PlanForge.Agents;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Presentation;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Abstractions.SkillAliases;
using PlanForge.Application;
using PlanForge.Application.Contracts.Handlers.Documents;
using PlanForge.Application.Contracts.Handlers.Planning;
using PlanForge.Application.Contracts.Models.BlueprintDiscussion;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.SwapSuggestions;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Application.Services.Planning;
using PlanForge.Application.Services.Plans;
using PlanForge.Application.Services.Projects;
using PlanForge.Application.Services.ResourcePool;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Agents;
using PlanForge.Infrastructure.Agents.Presentation;
using PlanForge.Infrastructure.BlueprintChat;
using PlanForge.Infrastructure.Documents;
using PlanForge.Infrastructure.Ownership;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Persistence.Repositories;
using PlanForge.Infrastructure.Planning;
using PlanForge.Infrastructure.SwapChat;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests;

/// <summary>Checks the composition: what the app registers, built from configuration like the checked-in settings.</summary>
public sealed class InfrastructureRegistrationTests
{
    private const string BuiltInUserId = "8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01";

    [Fact]
    public void The_planning_policy_is_a_singleton_built_from_configuration()
    {
        using ServiceProvider provider = BuildProvider(Settings(("PlanningPolicy:DefaultWeeklyCapacityHours", "35"), ("PlanningPolicy:MaximumWeeklyCapacityHours", "50")));

        var policy = provider.GetRequiredService<WeeklyCapacityPolicy>();

        policy.DefaultHours.ShouldBe(35m);
        policy.MaximumHours.ShouldBe(50m);
        provider.GetRequiredService<WeeklyCapacityPolicy>().ShouldBeSameAs(policy);
    }

    [Fact]
    public void The_policy_defaults_are_forty_and_sixty_hours_when_nothing_is_configured()
    {
        using ServiceProvider provider = BuildProvider();

        var policy = provider.GetRequiredService<WeeklyCapacityPolicy>();

        policy.DefaultHours.ShouldBe(40m);
        policy.MaximumHours.ShouldBe(60m);
    }

    [Fact]
    public void An_invalid_planning_policy_fails_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(Settings(("PlanningPolicy:DefaultWeeklyCapacityHours", "70")));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<WeeklyCapacityPolicy>());

        error.Message.ShouldContain("PlanningPolicy:DefaultWeeklyCapacityHours (70) must not exceed PlanningPolicy:MaximumWeeklyCapacityHours (60).");
    }

    [Fact]
    public void The_current_user_is_the_built_in_user()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<ICurrentUser>().Id.ShouldBe(new UserId(new Guid(BuiltInUserId)));
    }

    [Fact]
    public void A_missing_built_in_user_fails_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(SettingsWithout("Ownership:BuiltInUserId"));
        using IServiceScope scope = provider.CreateScope();

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => scope.ServiceProvider.GetRequiredService<ICurrentUser>());

        error.Message.ShouldContain("Ownership:BuiltInUserId");
    }

    [Fact]
    public void A_missing_connection_string_fails_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(SettingsWithout("Persistence:ConnectionString"));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<PersistenceOptions>>().Value);

        error.Message.ShouldContain("Persistence:ConnectionString");
    }

    [Fact]
    public void A_planning_policy_with_too_many_decimals_fails_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(Settings(("PlanningPolicy:DefaultWeeklyCapacityHours", "37.125")));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<WeeklyCapacityPolicy>());

        error.Message.ShouldContain("PlanningPolicy:DefaultWeeklyCapacityHours (37.125) can have at most 2 decimal places.");
    }

    [Fact]
    public void Every_resource_pool_handler_can_be_resolved_with_its_ports()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        Type[] handlers =
        [
            typeof(ListTeamMembersHandler),
            typeof(GetTeamMemberHandler),
            typeof(AddTeamMemberHandler),
            typeof(UpdateTeamMemberHandler),
            typeof(DeleteTeamMemberHandler),
            typeof(GetTeamMemberRulesHandler),
        ];

        foreach (Type handler in handlers)
        {
            scope.ServiceProvider.GetRequiredService(handler).ShouldBeOfType(handler);
        }
    }

    [Fact]
    public void The_swap_chat_limits_are_a_singleton_built_from_configuration()
    {
        using ServiceProvider provider = BuildProvider(Settings(("SwapChat:MaxTurns", "4"), ("SwapChat:MaxMessageCharacters", "300")));

        var limits = provider.GetRequiredService<SwapChatLimits>();

        limits.ShouldBe(new SwapChatLimits(4, 300));
        provider.GetRequiredService<SwapChatLimits>().ShouldBeSameAs(limits);
    }

    [Fact]
    public void The_swap_chat_limits_come_from_the_checked_in_settings()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<SwapChatLimits>().ShouldBe(new SwapChatLimits(6, 500));
    }

    [Fact]
    public void Invalid_swap_chat_limits_fail_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(Settings(("SwapChat:MaxTurns", "0")));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<SwapChatOptions>>().Value);

        error.Message.ShouldContain("SwapChat:MaxTurns (0)");
    }

    [Fact]
    public void The_blueprint_chat_limits_are_a_singleton_built_from_configuration()
    {
        using ServiceProvider provider = BuildProvider(Settings(("BlueprintChat:MaxTurns", "4"), ("BlueprintChat:MaxMessageCharacters", "300")));

        var limits = provider.GetRequiredService<BlueprintChatLimits>();

        limits.ShouldBe(new BlueprintChatLimits(4, 300));
        provider.GetRequiredService<BlueprintChatLimits>().ShouldBeSameAs(limits);
    }

    [Fact]
    public void The_blueprint_chat_limits_come_from_the_checked_in_settings()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<BlueprintChatLimits>().ShouldBe(new BlueprintChatLimits(8, 500));
    }

    [Fact]
    public void Invalid_blueprint_chat_limits_fail_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(Settings(("BlueprintChat:MaxTurns", "0")));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<BlueprintChatOptions>>().Value);

        error.Message.ShouldContain("BlueprintChat:MaxTurns (0)");
    }

    [Fact]
    public void The_blueprint_advisor_limits_are_bound_from_the_checked_in_settings()
    {
        using ServiceProvider provider = BuildProvider();

        BlueprintAdvisorOptions options = provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>().Value.BlueprintAdvisor;

        options.MaxPoolSkillNames.ShouldBe(200);
        options.MaxEvidenceQuotesPerChoice.ShouldBe(3);
    }

    [Fact]
    public void The_swap_suggester_pool_name_cap_is_bound_from_the_checked_in_settings()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>().Value.SwapSuggester.MaxPoolSkillNames.ShouldBe(200);
    }

    [Fact]
    public void The_agents_library_options_are_bound_from_the_PlanForgeAgents_section()
    {
        using ServiceProvider provider = BuildProvider(Settings(("PlanForgeAgents:MaxRepairAttempts", "3"), ("PlanForgeAgents:MaxSuggestionInputSkills", "50")));

        PlanForgeAgentsOptions options = provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>().Value;

        options.MaxRepairAttempts.ShouldBe(3);
        options.MaxSuggestionInputSkills.ShouldBe(50);
    }

    [Fact]
    public void Invalid_agents_library_options_fail_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(Settings(("PlanForgeAgents:MaxSuggestionInputSkills", "0")));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<PlanForgeAgentsOptions>>().Value);

        error.Message.ShouldContain("MaxSuggestionInputSkills");
    }

    [Fact]
    public void The_alias_repository_and_the_library_facades_resolve_with_the_domain_normaliser()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<ISkillAliasGroupRepository>().ShouldBeOfType<SkillAliasGroupRepository>();
        scope.ServiceProvider.GetRequiredService<ISkillNameNormaliser>().ShouldBeOfType<DomainSkillNameNormaliser>();
        scope.ServiceProvider.GetRequiredService<ISkillAliasSuggester>().ShouldNotBeNull();
    }

    [Fact]
    public void The_job_and_the_request_share_one_current_user_per_scope()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<ICurrentUser>().ShouldBeSameAs(scope.ServiceProvider.GetRequiredService<JobCurrentUser>());
    }

    [Fact]
    public void The_ingestion_policy_and_chunking_settings_are_built_from_configuration()
    {
        using ServiceProvider provider = BuildProvider(Settings(("Ingestion:ChunkCharacterBudget", "1000"), ("Ingestion:ChunkOverlapCharacters", "100"), ("Ingestion:MaxChunksPerDocument", "7")));

        provider.GetRequiredService<ChunkingSettings>().CharacterBudget.ShouldBe(1_000);
        provider.GetRequiredService<ChunkingSettings>().OverlapCharacters.ShouldBe(100);
        provider.GetRequiredService<IngestionPolicy>().MaxChunksPerDocument.ShouldBe(7);
    }

    [Fact]
    public void Invalid_ingestion_options_fail_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(Settings(("Ingestion:MaxFileBytes", "0")));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<IngestionOptions>>().Value);

        error.Message.ShouldContain("Ingestion:MaxFileBytes");
    }

    [Fact]
    public void The_document_ports_resolve_to_their_adapters()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        provider.GetRequiredService<IDocumentFileStore>().ShouldBeOfType<LocalDocumentFileStore>();
        scope.ServiceProvider.GetRequiredService<IProjectRepository>().ShouldBeOfType<ProjectRepository>();
        scope.ServiceProvider.GetRequiredService<IRequirementsDocumentRepository>().ShouldBeOfType<RequirementsDocumentRepository>();
        scope.ServiceProvider.GetRequiredService<IDocumentChunkStore>().ShouldBeOfType<DocumentChunkStore>();
    }

    [Fact]
    public void The_ingestion_ports_resolve_to_the_one_shared_instance_of_their_adapter()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<IIngestionJobScheduler>().ShouldBeSameAs(provider.GetRequiredService<ChannelIngestionJobScheduler>());
        provider.GetRequiredService<IIngestionProgressPublisher>().ShouldBeSameAs(provider.GetRequiredService<IngestionProgressHub>());
        provider.GetRequiredService<IIngestionProgressFeed>().ShouldBeSameAs(provider.GetRequiredService<IngestionProgressHub>());
        provider.GetRequiredService<IIngestionCancellation>().ShouldBeSameAs(provider.GetRequiredService<ActiveIngestionJobs>());
        provider.GetRequiredService<IDocumentFileStore>().ShouldBeSameAs(provider.GetRequiredService<LocalDocumentFileStore>());
    }

    [Fact]
    public void The_five_extractors_are_registered_in_order_and_the_ingestion_handlers_resolve()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        provider.GetServices<IDocumentTextExtractor>().Select(extractor => extractor.GetType())
            .ShouldBe([typeof(PlainTextExtractor), typeof(MarkdownExtractor), typeof(PdfTextExtractor), typeof(WordDocumentExtractor), typeof(PowerPointExtractor)]);
        scope.ServiceProvider.GetRequiredService<IProcessRequirementsDocumentHandler>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IRecoverInterruptedDocumentHandler>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<IFailUnprocessedDocumentHandler>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<GetProjectRulesHandler>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<GetProjectRulesHandler>().Handle().AcceptedFileExtensions
            .ShouldBe([".txt", ".md", ".markdown", ".pdf", ".docx", ".pptx"]);
        scope.ServiceProvider.GetRequiredService<IngestionRecoveryQueries>().ShouldNotBeNull();
    }

    [Fact]
    public void The_host_migrates_then_recovers_then_runs_the_worker()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetServices<IHostedService>().Select(service => service.GetType())
            .ShouldBe([typeof(DatabaseInitializer), typeof(IngestionRecoveryService), typeof(IngestionWorker), typeof(PlanningRecoveryService), typeof(PlanningJobWorker)], ignoreOrder: false);
    }

    [Fact]
    public void The_database_initializer_runs_when_the_host_starts()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetServices<IHostedService>().ShouldContain(service => service is DatabaseInitializer);
    }

    [Fact]
    public void The_planning_settings_combine_the_library_parallelism_with_the_resume_limit()
    {
        using ServiceProvider provider = BuildProvider(Settings(("PlanningRuns:MaxResumeAttempts", "5")));

        var settings = provider.GetRequiredService<PlanningRunSettings>();

        settings.MaxResumeAttempts.ShouldBe(5);
        settings.MapParallelism.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void A_resume_limit_below_one_is_rejected_when_the_options_are_read()
    {
        using ServiceProvider provider = BuildProvider(Settings(("PlanningRuns:MaxResumeAttempts", "0")));

        Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<PlanningRunsOptions>>().Value);
    }

    [Fact]
    public void One_scheduler_serves_the_use_cases_and_the_worker()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<IPlanningJobScheduler>().ShouldBeSameAs(provider.GetRequiredService<ChannelPlanningJobScheduler>());
    }

    [Fact]
    public void The_planning_use_cases_and_adapters_resolve_in_a_scope()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();
        IServiceProvider services = scope.ServiceProvider;

        services.GetRequiredService<StartPlanningRunHandler>().ShouldNotBeNull();
        services.GetRequiredService<IRunPlanningJobHandler>().ShouldNotBeNull();
        services.GetRequiredService<IRecoverInterruptedPlanningRunHandler>().ShouldNotBeNull();
        services.GetRequiredService<GetPlanningRunHandler>().ShouldNotBeNull();
        services.GetRequiredService<GetPlanningRunEvidenceHandler>().ShouldNotBeNull();
        services.GetRequiredService<IRequirementsDocumentSource>().ShouldBeOfType<EfRequirementsDocumentSource>();
        services.GetRequiredService<IPlanningCheckpointStore>().ShouldBeOfType<EfPlanningCheckpointStore>();
        services.GetRequiredService<IPlanningRunRepository>().ShouldBeOfType<PlanningRunRepository>();
        services.GetRequiredService<IPlanVersionRepository>().ShouldBeOfType<PlanVersionRepository>();
        services.GetRequiredService<GetLatestPlanVersionHandler>().ShouldNotBeNull();
        services.GetRequiredService<GetPlanVersionHandler>().ShouldNotBeNull();
        services.GetRequiredService<ChangeTaskEstimateHandler>().ShouldNotBeNull();
    }

    [Fact]
    public void The_allocation_policy_comes_from_the_planning_allocation_settings()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<AllocationPolicy>().ShouldBe(new AllocationPolicy(0.8m, 4m, 400m));
    }

    [Fact]
    public void The_risk_policy_comes_from_the_planning_policy_settings()
    {
        using ServiceProvider provider = BuildProvider(Settings(("PlanningPolicy:OverloadThresholdPercent", "90"), ("PlanningPolicy:BottleneckMinimumDependants", "4")));

        provider.GetRequiredService<RiskPolicy>().ShouldBe(new RiskPolicy(90m, 4));
    }

    [Fact]
    public void An_invalid_allocation_setting_fails_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(Settings(("Planning:Allocation:CapacityCeiling", "1.5")));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<AllocationPolicy>());

        error.Message.ShouldContain("Planning:Allocation:CapacityCeiling (1.5) must be more than 0 and at most 1.");
    }

    [Fact]
    public void The_database_context_connects_to_the_configured_server()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        string? connectionString = scope.ServiceProvider.GetRequiredService<PlanForgeDbContext>().Database.GetConnectionString();

        connectionString.ShouldNotBeNull();
        connectionString.ShouldContain("Database=planforge");
    }

    [Fact]
    public void The_deck_add_on_answers_for_the_deck_generator_and_the_export_use_case_resolves()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        provider.GetRequiredService<IDeckGenerator>().ShouldNotBeOfType<DeckExportNotInstalled>();
        scope.ServiceProvider.GetRequiredService<ExportPlanDeckHandler>().ShouldNotBeNull();
    }

    [Fact]
    public async Task Without_the_add_on_the_deck_generator_reports_not_installed()
    {
        var generator = new DeckExportNotInstalled();

        DeckResult result = await generator.GenerateAsync(
            new DeckRequest("Plan", 1, DateTimeOffset.UnixEpoch, DeckTone.Executive, 1m, new DeckTotals(0, 0, 0, 0m, 0m, 0m, 0m, 0), new DeckPolicy(0.8m, 4m, 40m), [], [], [], [], []),
            TestContext.Current.CancellationToken);

        result.Outcome.ShouldBe(DeckOutcome.NotInstalled);
        result.Content.ShouldBeNull();
    }

    // The checked-in settings, except the ones a test changes or removes.
    private static Dictionary<string, string?> Settings(params (string Key, string Value)[] overrides)
    {
        Dictionary<string, string?> settings = new()
        {
            ["Ownership:BuiltInUserId"] = BuiltInUserId,
            ["Persistence:ConnectionString"] = "Host=127.0.0.1;Port=5432;Database=planforge;Username=planforge;Password=planforge-dev-only",
            ["Ingestion:DataFolder"] = "data",
            ["Ingestion:MaxFileBytes"] = "104857600",
            ["Ingestion:MaxChunksPerDocument"] = "500",
            ["Ingestion:ChunkCharacterBudget"] = "48000",
            ["Ingestion:ChunkOverlapCharacters"] = "400",
            ["Ingestion:MaxProcessingAttempts"] = "3",
            ["Ingestion:MaxPackageEntries"] = "10000",
            ["Ingestion:MaxPackagePartBytes"] = "268435456",
            ["Ingestion:MaxPackageElementCharacters"] = "4000000",
            ["Ingestion:MinPdfCharactersPerPage"] = "40",
            ["PlanningRuns:MaxResumeAttempts"] = "3",
            ["Planning:Allocation:CapacityCeiling"] = "0.8",
            ["Planning:Allocation:MinimumSplitHours"] = "4",
            ["Planning:Allocation:MaxTaskHours"] = "400",
        };

        foreach ((string key, string value) in overrides)
        {
            settings[key] = value;
        }

        return settings;
    }

    private static Dictionary<string, string?> SettingsWithout(string key)
    {
        Dictionary<string, string?> settings = Settings();
        settings.Remove(key);
        return settings;
    }

    private static IHostEnvironment HostAt() => IngestionData.HostAt(Path.GetTempPath());

    private static ServiceProvider BuildProvider(Dictionary<string, string?>? settings = null)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? Settings()).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddSingleton(HostAt())
            .AddSingleton(configuration)
            .AddApplication()
            .AddInfrastructure(configuration)
            .BuildServiceProvider(validateScopes: true);
    }
}
