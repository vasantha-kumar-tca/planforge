using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.SkillAliases;
using PlanForge.Agents.Abstractions.WhatIf;
using PlanForge.Agents.ExternalTools;
using PlanForge.Agents.Tests.TestDoubles;

namespace PlanForge.Agents.Tests;

public sealed class RegistrationTests
{
    private static PlanForgeAgentsOptions OptionsOf(ServiceCollection services) =>
        services.BuildServiceProvider().GetRequiredService<IOptions<PlanForgeAgentsOptions>>().Value;

    [Fact]
    public void Startup_fails_with_a_clear_message_when_the_host_registers_no_skill_name_normaliser()
    {
        ServiceCollection services = AgentServices.Host(withNormaliser: false);
        services.AddPlanForgeAgents();

        OptionsValidationException failure = Should.Throw<OptionsValidationException>(() => OptionsOf(services));

        failure.Message.ShouldContain(nameof(ISkillNameNormaliser));
        failure.Message.ShouldContain("Register an implementation");
    }

    [Fact]
    public void Startup_passes_when_the_normaliser_is_registered()
    {
        ServiceCollection services = AgentServices.Host();
        services.AddPlanForgeAgents();

        PlanForgeAgentsOptions options = OptionsOf(services);

        options.MaxRepairAttempts.ShouldBe(1);
        options.MaxSuggestionInputSkills.ShouldBe(200);
        options.MaxWhatIfChanges.ShouldBe(10);
        options.PromptOverrides.ShouldBeEmpty();
        options.MapParallelism.ShouldBe(4);
        options.MapBatchSizePerWorker.ShouldBe(2);
        options.MinQuoteCharacters.ShouldBe(12);
        options.MaxQuoteCharacters.ShouldBe(600);
    }

    [Theory]
    [InlineData(0, 2, 12, 600)]
    [InlineData(17, 2, 12, 600)]
    [InlineData(4, 0, 12, 600)]
    [InlineData(4, 11, 12, 600)]
    [InlineData(4, 2, 0, 600)]
    [InlineData(4, 2, 12, 11)]
    public void Startup_fails_when_a_planning_option_is_out_of_range(int mapParallelism, int batchSize, int minQuote, int maxQuote)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options =>
        {
            options.MapParallelism = mapParallelism;
            options.MapBatchSizePerWorker = batchSize;
            options.MinQuoteCharacters = minQuote;
            options.MaxQuoteCharacters = maxQuote;
        });
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services));
    }

    [Theory]
    [InlineData(1, 1, 1, 1)]
    [InlineData(16, 10, 12, 12)]
    public void Startup_accepts_planning_options_on_their_boundaries(int mapParallelism, int batchSize, int minQuote, int maxQuote)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options =>
        {
            options.MapParallelism = mapParallelism;
            options.MapBatchSizePerWorker = batchSize;
            options.MinQuoteCharacters = minQuote;
            options.MaxQuoteCharacters = maxQuote;
        });
        services.AddPlanForgeAgents();

        OptionsOf(services).MapParallelism.ShouldBe(mapParallelism);
    }

    [Theory]
    [InlineData(999)]
    [InlineData(50_001)]
    public void Startup_fails_when_the_intake_sample_size_is_out_of_range(int maxSampleCharacters)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => options.IntakeCheck.MaxSampleCharacters = maxSampleCharacters);
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services));
    }

    [Theory]
    [InlineData(1_000)]
    [InlineData(50_000)]
    public void Startup_accepts_the_intake_sample_size_on_its_boundaries(int maxSampleCharacters)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => options.IntakeCheck.MaxSampleCharacters = maxSampleCharacters);
        services.AddPlanForgeAgents();

        OptionsOf(services).IntakeCheck.MaxSampleCharacters.ShouldBe(maxSampleCharacters);
    }

    [Theory]
    [InlineData(-1, 200)]
    [InlineData(1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 200, 0)]
    [InlineData(1, 200, 11)]
    public void Startup_fails_when_an_option_is_out_of_range(int maxRepairAttempts, int maxSuggestionInputSkills, int maxWhatIfChanges = 10)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options =>
        {
            options.MaxRepairAttempts = maxRepairAttempts;
            options.MaxSuggestionInputSkills = maxSuggestionInputSkills;
            options.MaxWhatIfChanges = maxWhatIfChanges;
        });
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services));
    }

    [Fact]
    public void Startup_accepts_the_most_what_if_changes_the_host_allows()
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => options.MaxWhatIfChanges = WhatIfParseLimits.MaxChanges);
        services.AddPlanForgeAgents();

        OptionsOf(services).MaxWhatIfChanges.ShouldBe(WhatIfParseLimits.MaxChanges);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_001)]
    public void Startup_fails_when_the_swap_suggester_pool_skill_limit_is_out_of_range(int maxPoolSkillNames)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => options.SwapSuggester.MaxPoolSkillNames = maxPoolSkillNames);
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    [InlineData(1_000)]
    public void Startup_accepts_the_swap_suggester_pool_skill_limit_on_its_boundaries(int maxPoolSkillNames)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => options.SwapSuggester.MaxPoolSkillNames = maxPoolSkillNames);
        services.AddPlanForgeAgents();

        OptionsOf(services).SwapSuggester.MaxPoolSkillNames.ShouldBe(maxPoolSkillNames);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_001)]
    public void Startup_fails_when_the_blueprint_advisor_pool_skill_limit_is_out_of_range(int maxPoolSkillNames)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => options.BlueprintAdvisor.MaxPoolSkillNames = maxPoolSkillNames);
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void Startup_fails_when_the_blueprint_advisor_quote_limit_is_out_of_range(int maxQuotes)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => options.BlueprintAdvisor.MaxEvidenceQuotesPerChoice = maxQuotes);
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(200, 3)]
    [InlineData(1_000, 10)]
    public void Startup_accepts_the_blueprint_advisor_limits_on_their_boundaries(int maxPoolSkillNames, int maxQuotes)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options =>
        {
            options.BlueprintAdvisor.MaxPoolSkillNames = maxPoolSkillNames;
            options.BlueprintAdvisor.MaxEvidenceQuotesPerChoice = maxQuotes;
        });
        services.AddPlanForgeAgents();

        PlanForgeAgentsOptions options = OptionsOf(services);
        options.BlueprintAdvisor.MaxPoolSkillNames.ShouldBe(maxPoolSkillNames);
        options.BlueprintAdvisor.MaxEvidenceQuotesPerChoice.ShouldBe(maxQuotes);
    }

    [Fact]
    public void Startup_fails_when_a_prompt_override_names_an_unknown_agent()
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => options.PromptOverrides["NoSuchAgent"] = "text");
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services)).Message.ShouldContain("NoSuchAgent");
    }

    [Theory]
    [InlineData(0, 5, 500, 8000)]
    [InlineData(121, 5, 500, 8000)]
    [InlineData(20, 0, 500, 8000)]
    [InlineData(20, 5, 0, 8000)]
    [InlineData(20, 5, 500, 0)]
    public void Startup_fails_when_an_external_tool_limit_is_out_of_range(int timeoutSeconds, int calls, int argumentCharacters, int resultCharacters)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options =>
        {
            options.ExternalTools.CallTimeout = TimeSpan.FromSeconds(timeoutSeconds);
            options.ExternalTools.MaxCallsPerStep = calls;
            options.ExternalTools.MaxArgumentCharacters = argumentCharacters;
            options.ExternalTools.MaxResultCharacters = resultCharacters;
        });
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services)).Message.ShouldContain("ExternalTools");
    }

    [Theory]
    [InlineData(nameof(ExternalToolLimitsOptions.CallsPerExpectedChoice), -1)]
    [InlineData(nameof(ExternalToolLimitsOptions.CallsPerExpectedChoice), 4)]
    [InlineData(nameof(ExternalToolLimitsOptions.MaxCallsPerStepCeiling), 4)]
    [InlineData(nameof(ExternalToolLimitsOptions.MaxCallsPerStepCeiling), 31)]
    [InlineData(nameof(ExternalToolLimitsOptions.MaxReferencesPerChoice), 0)]
    [InlineData(nameof(ExternalToolLimitsOptions.MaxReferencesPerChoice), 6)]
    [InlineData(nameof(ExternalToolLimitsOptions.MaxReferencesPerNarrative), 0)]
    [InlineData(nameof(ExternalToolLimitsOptions.MaxReferencesPerNarrative), 6)]
    public void Startup_fails_when_a_citation_or_budget_limit_is_out_of_range(string property, int value)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => typeof(ExternalToolLimitsOptions).GetProperty(property).ShouldNotBeNull().SetValue(options.ExternalTools, value));
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services)).Message.ShouldContain(property);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Startup_fails_when_the_display_target_length_is_too_small_to_show_anything(int length)
    {
        ServiceCollection services = AgentServices.Host();
        services.Configure<PlanForgeAgentsOptions>(options => options.ExternalTools.MaxDisplayTargetLength = length);
        services.AddPlanForgeAgents();

        Should.Throw<OptionsValidationException>(() => OptionsOf(services)).Message.ShouldContain(nameof(ExternalToolLimitsOptions.MaxDisplayTargetLength));
    }

    [Fact]
    public void The_external_tool_limits_default_to_the_values_of_the_design()
    {
        ServiceCollection services = AgentServices.Host();
        services.AddPlanForgeAgents();

        ExternalToolLimitsOptions limits = OptionsOf(services).ExternalTools;

        limits.MaxCallsPerStep.ShouldBe(5);
        limits.MaxArgumentCharacters.ShouldBe(500);
        limits.MaxResultCharacters.ShouldBe(8000);
        limits.CallTimeout.ShouldBe(TimeSpan.FromSeconds(20));
        limits.MaxDisplayTargetLength.ShouldBe(80);
        limits.CallsPerExpectedChoice.ShouldBe(1);
        limits.MaxCallsPerStepCeiling.ShouldBe(15);
        limits.MaxReferencesPerChoice.ShouldBe(3);
        limits.MaxReferencesPerNarrative.ShouldBe(2);
    }

    [Fact]
    public void Without_a_host_registration_the_library_uses_the_source_with_no_tools()
    {
        ServiceCollection services = AgentServices.Host();
        services.AddPlanForgeAgents();
        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<IExternalToolSource>().ShouldBeOfType<NoExternalToolSource>();
    }

    [Fact]
    public void Registering_twice_adds_nothing_the_second_time()
    {
        ServiceCollection once = AgentServices.Host();
        once.AddPlanForgeAgents();
        ServiceCollection twice = AgentServices.Host();
        twice.AddPlanForgeAgents().AddPlanForgeAgents();

        twice.Count.ShouldBe(once.Count);
    }

    [Fact]
    public void A_host_registration_of_the_suggester_is_kept()
    {
        ServiceCollection services = AgentServices.Host();
        ISkillAliasSuggester hostChoice = Substitute.For<ISkillAliasSuggester>();
        services.AddScoped(_ => hostChoice);
        services.AddPlanForgeAgents();

        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<ISkillAliasSuggester>().ShouldBeSameAs(hostChoice);
    }

    [Fact]
    public void The_allocation_reviewer_is_available_as_its_abstraction_without_any_chat_client()
    {
        using ServiceProvider provider = AgentServices.Build();
        using IServiceScope scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IAllocationReviewer>().ShouldNotBeNull();
    }

    [Fact]
    public void The_plan_allocator_needs_no_host_registration_and_no_chat_client()
    {
        using ServiceProvider provider = AgentServices.Build();

        provider.GetRequiredService<IPlanAllocator>().ShouldNotBeNull();
    }

    [Fact]
    public void The_suggester_is_available_as_its_abstraction_without_any_chat_client()
    {
        using ServiceProvider provider = AgentServices.Build();
        using IServiceScope scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<ISkillAliasSuggester>().ShouldNotBeNull();
    }

    [Fact]
    public void The_planning_workflow_resolves_from_a_scope_once_the_host_gives_its_four_ports()
    {
        ServiceCollection services = AgentServices.Host();
        services.AddSingleton(Substitute.For<IRequirementsDocumentSource>());
        services.AddSingleton(Substitute.For<IPlanningCheckpointStore>());
        services.AddSingleton(Substitute.For<IResourcePoolSource>());
        services.AddSingleton(Substitute.For<ISkillAliasSource>());
        services.AddPlanForgeAgents().AddPlanForgeAgents();

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IPlanningWorkflow>().TopologyVersion.ShouldBe(5);
    }

    [Fact]
    public void The_alias_suggester_is_a_known_agent()
    {
        AgentCatalog.All.ShouldContain(agent => agent.Name == AgentNames.SkillAliasSuggester);
    }

    [Fact]
    public void The_swap_suggester_is_a_known_agent_without_tool_calling_or_external_tools()
    {
        AgentDescriptor descriptor = AgentCatalog.All.Single(agent => agent.Name == AgentNames.SwapSuggester);

        descriptor.RequiresToolCalling.ShouldBeFalse();
        descriptor.AcceptsExternalTools.ShouldBeFalse();
    }

    [Fact]
    public void The_blueprint_advisor_is_a_known_agent_without_tool_calling_or_external_tools()
    {
        AgentDescriptor descriptor = AgentCatalog.All.Single(agent => agent.Name == AgentNames.BlueprintAdvisor);

        descriptor.RequiresToolCalling.ShouldBeFalse();
        descriptor.AcceptsExternalTools.ShouldBeFalse();
    }
}
