using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Tests.TestDoubles;

/// <summary>Builds the container a host would build: the library plus the host's own registrations.</summary>
internal static class AgentServices
{
    public static ServiceCollection Host(bool withNormaliser = true)
    {
        ServiceCollection services = [];
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        if (withNormaliser)
        {
            services.AddSingleton<ISkillNameNormaliser, UpperCaseSkillNameNormaliser>();
        }

        return services;
    }

    public static ServiceProvider Build(IChatClient? defaultClient = null, Action<ReqMapperAgentsOptions>? configure = null)
    {
        ServiceCollection services = Host();
        if (defaultClient is not null)
        {
            services.AddSingleton(defaultClient);
        }

        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.AddReqMapperAgents();

        return services.BuildServiceProvider();
    }
}
