using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Application.Contracts.Models.Integrations;
using PlanForge.Application.Contracts.Services.Integrations;
using PlanForge.Infrastructure.Agents.ExternalTools;

namespace PlanForge.Infrastructure.Tests.Agents.ExternalTools;

public sealed class ExternalToolsRegistrationTests
{
    private static ServiceCollection Register(IConfiguration configuration)
    {
        ServiceCollection services = new();
        services.AddInfrastructure(configuration);

        return services;
    }

    private static Type? ImplementationOf<T>(ServiceCollection services) =>
        services.LastOrDefault(descriptor => descriptor.ServiceType == typeof(T))?.ImplementationType;

    [Fact]
    public void Without_servers_the_library_keeps_its_Null_Object_and_nothing_here_is_registered()
    {
        ServiceCollection services = Register(new ConfigurationBuilder().Build());

        ImplementationOf<IExternalToolSource>(services).ShouldNotBe(typeof(McpExternalToolSource));
        ImplementationOf<IMcpServerCatalog>(services).ShouldBeNull();
        services.ShouldNotContain(descriptor => descriptor.ImplementationType == typeof(ExternalToolsStartupProbe));
    }

    [Fact]
    public void Without_servers_the_status_reader_still_answers_not_configured()
    {
        IConfiguration configuration = new ConfigurationBuilder().Build();
        ServiceCollection services = Register(configuration);
        services.AddSingleton(configuration);
        using ServiceProvider provider = services.BuildServiceProvider();

        ExternalToolsSnapshot snapshot = provider.GetRequiredService<IExternalToolsStatusReader>().Read();

        snapshot.State.ShouldBe(ExternalToolsProbeState.NotConfigured);
        snapshot.Servers.ShouldBeEmpty();
    }

    [Fact]
    public void With_a_server_the_mcp_adapter_answers_for_the_port()
    {
        ServiceCollection services = Register(ExternalToolsSettings.Valid().ToConfiguration());

        ImplementationOf<IExternalToolSource>(services).ShouldBe(typeof(McpExternalToolSource));
        ImplementationOf<IMcpServerCatalog>(services).ShouldBe(typeof(McpServerCatalog));
        services.ShouldContain(descriptor => descriptor.ServiceType == typeof(IHostedService) && descriptor.ImplementationType == typeof(ExternalToolsStartupProbe));
    }
}
