using Microsoft.Extensions.Options;
using PlanForge.Application.Contracts.Models.Integrations;
using PlanForge.Infrastructure.Agents.ExternalTools;

namespace PlanForge.Infrastructure.Tests.Agents.ExternalTools;

public sealed class ExternalToolsProbeResultsTests
{
    private static ExternalToolsProbeResults Results(ExternalToolsSettings settings) => new(Options.Create(settings.Bind()));

    [Fact]
    public void With_no_server_configured_the_state_is_not_configured_and_no_server_is_listed()
    {
        ExternalToolsProbeResults results = new(Options.Create(new ExternalToolsOptions()));

        ExternalToolsSnapshot snapshot = results.Read();

        snapshot.State.ShouldBe(ExternalToolsProbeState.NotConfigured);
        snapshot.Servers.ShouldBeEmpty();
    }

    [Fact]
    public void Before_the_probe_runs_a_configured_server_is_pending_with_its_host_and_grants()
    {
        ExternalToolsSnapshot snapshot = Results(ExternalToolsSettings.Valid()).Read();

        snapshot.State.ShouldBe(ExternalToolsProbeState.Pending);
        ExternalToolServerSnapshot server = snapshot.Servers.ShouldHaveSingleItem();
        server.Status.ShouldBe(ExternalToolServerStatus.Pending);
        server.Host.ShouldBe(ExternalToolsSettings.AllowedHost);
        server.AgentTools.Count.ShouldBe(2);
        server.CheckedAt.ShouldBeNull();
    }

    [Fact]
    public void The_host_never_carries_a_path_query_or_credentials()
    {
        ExternalToolsSettings settings = ExternalToolsSettings.Valid().WithServer("Url", "https://user:secret@docs.example.test/mcp?key=abc");

        string host = Results(settings).Read().Servers.ShouldHaveSingleItem().Host;

        host.ShouldBe("docs.example.test");
    }

    [Fact]
    public void The_state_moves_from_running_to_completed()
    {
        ExternalToolsProbeResults results = Results(ExternalToolsSettings.Valid());

        results.Start();
        results.Read().State.ShouldBe(ExternalToolsProbeState.Running);
        results.Complete();

        results.Read().State.ShouldBe(ExternalToolsProbeState.Completed);
    }

    [Fact]
    public void With_no_server_configured_starting_the_probe_keeps_the_state_not_configured()
    {
        ExternalToolsProbeResults results = new(Options.Create(new ExternalToolsOptions()));

        results.Start();

        results.Read().State.ShouldBe(ExternalToolsProbeState.NotConfigured);
    }
}
