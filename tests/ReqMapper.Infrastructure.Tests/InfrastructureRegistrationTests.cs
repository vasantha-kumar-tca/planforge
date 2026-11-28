using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ReqMapper.Agents;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.SkillAliases;
using ReqMapper.Application;
using ReqMapper.Application.SkillAliases;
using ReqMapper.Infrastructure.Agents;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Application.Ownership;
using ReqMapper.Application.ResourcePool.AddTeamMember;
using ReqMapper.Application.ResourcePool.DeleteTeamMember;
using ReqMapper.Application.ResourcePool.GetTeamMember;
using ReqMapper.Application.ResourcePool.GetTeamMemberRules;
using ReqMapper.Application.ResourcePool.ListTeamMembers;
using ReqMapper.Application.ResourcePool.UpdateTeamMember;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Tests;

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

        provider.GetRequiredService<ICurrentUser>().Id.ShouldBe(new UserId(new Guid(BuiltInUserId)));
    }

    [Fact]
    public void A_missing_built_in_user_fails_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(SettingsWithout("Ownership:BuiltInUserId"));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<ICurrentUser>());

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
    public void The_agents_library_options_are_bound_from_the_ReqMapperAgents_section()
    {
        using ServiceProvider provider = BuildProvider(Settings(("ReqMapperAgents:MaxRepairAttempts", "3"), ("ReqMapperAgents:MaxSuggestionInputSkills", "50")));

        ReqMapperAgentsOptions options = provider.GetRequiredService<IOptions<ReqMapperAgentsOptions>>().Value;

        options.MaxRepairAttempts.ShouldBe(3);
        options.MaxSuggestionInputSkills.ShouldBe(50);
    }

    [Fact]
    public void Invalid_agents_library_options_fail_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = BuildProvider(Settings(("ReqMapperAgents:MaxSuggestionInputSkills", "0")));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<ReqMapperAgentsOptions>>().Value);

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
    public void The_database_initializer_runs_when_the_host_starts()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetServices<IHostedService>().ShouldContain(service => service is DatabaseInitializer);
    }

    [Fact]
    public void The_database_context_connects_to_the_configured_server()
    {
        using ServiceProvider provider = BuildProvider();
        using IServiceScope scope = provider.CreateScope();

        string? connectionString = scope.ServiceProvider.GetRequiredService<ReqMapperDbContext>().Database.GetConnectionString();

        connectionString.ShouldNotBeNull();
        connectionString.ShouldContain("Database=reqmapper");
    }

    // The checked-in settings, except the ones a test changes or removes.
    private static Dictionary<string, string?> Settings(params (string Key, string Value)[] overrides)
    {
        Dictionary<string, string?> settings = new()
        {
            ["Ownership:BuiltInUserId"] = BuiltInUserId,
            ["Persistence:ConnectionString"] = "Host=127.0.0.1;Port=5432;Database=reqmapper;Username=reqmapper;Password=reqmapper-dev-only",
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

    private static ServiceProvider BuildProvider(Dictionary<string, string?>? settings = null)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? Settings()).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddSingleton(configuration)
            .AddApplication()
            .AddInfrastructure(configuration)
            .BuildServiceProvider(validateScopes: true);
    }
}
