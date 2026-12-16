using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Tests.TestData;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>Builds the container a host would build: the library plus the host's own registrations.</summary>
internal static class AgentServices
{
    public static ServiceCollection Host(bool withNormaliser = true)
    {
        ServiceCollection services = [];
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        if (withNormaliser)
        {
            services.AddSingleton<ISkillNameNormaliser, UpperCaseSkillNameNormaliser>();
        }

        return services;
    }

    /// <summary>
    /// A host that can run the planning workflow. The intake checker, the analyst, the architect and the decomposer are registered under their
    /// own names and there is no default client, so an agent without a model reports it. The intake checker, the architect and the decomposer
    /// default to valid fakes (the intake checker finds something to build).
    /// </summary>
    public static ServiceProvider Planning(
        IChatClient? analyst,
        IRequirementsDocumentSource source,
        InMemoryCheckpointStore store,
        IChatClient? architect = null,
        bool architectConfigured = true,
        IResourcePoolSource? pool = null,
        IChatClient? decomposer = null,
        bool decomposerConfigured = true,
        IExternalToolSource? externalTools = null,
        IChatClient? intake = null,
        bool intakeConfigured = true)
    {
        ServiceCollection services = Host();
        services.AddSingleton(source);
        services.AddSingleton<IPlanningCheckpointStore>(store);
        services.AddSingleton<IResourcePoolSource>(pool ?? new InMemoryResourcePoolSource(PoolBuilder.DemoTeam.Snapshot));
        services.AddSingleton<ISkillAliasSource>(new InMemorySkillAliasSource(PoolBuilder.DemoTeam.DotNetFamily));
        if (intakeConfigured)
        {
            services.AddKeyedSingleton(AgentNames.IntakeChecker, intake ?? new IntakeChatClient());
        }

        if (analyst is not null)
        {
            services.AddKeyedSingleton(AgentNames.RequirementsAnalyst, analyst);
        }

        if (architectConfigured)
        {
            services.AddKeyedSingleton(AgentNames.SolutionArchitect, architect ?? new ArchitectChatClient());
        }

        if (decomposerConfigured)
        {
            services.AddKeyedSingleton(
                AgentNames.TaskDecomposer, decomposer ?? new ArchitectChatClient { DefaultAnswer = TaskBreakdownAnswers.Valid });
        }

        if (externalTools is not null)
        {
            services.AddSingleton(externalTools);
        }

        services.AddPlanForgeAgents();

        return services.BuildServiceProvider();
    }

    public static ServiceProvider Build(
        IChatClient? defaultClient = null, Action<PlanForgeAgentsOptions>? configure = null, Action<IServiceCollection>? configureServices = null)
    {
        ServiceCollection services = Host();
        configureServices?.Invoke(services);
        if (defaultClient is not null)
        {
            services.AddSingleton(defaultClient);
        }

        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.AddPlanForgeAgents();

        return services.BuildServiceProvider();
    }
}
