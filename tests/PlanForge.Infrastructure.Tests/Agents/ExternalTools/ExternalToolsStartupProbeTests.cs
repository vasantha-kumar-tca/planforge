using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PlanForge.Application.Contracts.Models.Integrations;
using PlanForge.Infrastructure.Agents.ExternalTools;

namespace PlanForge.Infrastructure.Tests.Agents.ExternalTools;

public sealed class ExternalToolsStartupProbeTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero));
    private readonly IOptions<ExternalToolsOptions> _options = Options.Create(ExternalToolsSettings.Valid().Bind());

    [Fact]
    public async Task A_catalog_that_throws_is_reported_and_the_probe_still_reaches_the_next_server()
    {
        FakeMcpServerCatalog catalog = new FakeMcpServerCatalog()
            .Throwing("First", new JsonException("bad payload"))
            .Serving("Second", new McpServerSession([], () => ValueTask.CompletedTask));
        using ExternalToolsStartupProbe probe = Probe(catalog, new ExternalToolsProbeResults(_options));

        Task running = await RunAsync(probe);

        catalog.Connected.ShouldBe(["First", "Second"]);
        running.IsCompletedSuccessfully.ShouldBeTrue();
    }

    [Fact]
    public async Task A_reachable_server_is_recorded_with_the_time_and_the_allowed_tools_it_does_not_offer()
    {
        ExternalToolsProbeResults results = new(_options);
        FakeMcpServerCatalog catalog = new FakeMcpServerCatalog()
            .Serving(ExternalToolsSettings.Server, new McpServerSession([AIFunctionFactory.Create(() => "ok", "other_tool")], () => ValueTask.CompletedTask));

        await RunAsync(Probe(catalog, results));

        ExternalToolsSnapshot snapshot = results.Read();
        snapshot.State.ShouldBe(ExternalToolsProbeState.Completed);
        ExternalToolServerSnapshot server = snapshot.Servers.ShouldHaveSingleItem();
        server.Status.ShouldBe(ExternalToolServerStatus.Reachable);
        server.FailureKind.ShouldBeNull();
        server.CheckedAt.ShouldBe(_clock.GetUtcNow());
        server.MissingTools.ShouldBe([ExternalToolsSettings.SearchTool]);
    }

    [Fact]
    public async Task An_unreachable_server_is_recorded_with_its_failure_kind()
    {
        ExternalToolsProbeResults results = new(_options);
        FakeMcpServerCatalog catalog = new FakeMcpServerCatalog()
            .Serving(ExternalToolsSettings.Server, McpServerSession.UnavailableBecause(ExternalToolFailureKind.Timeout));

        await RunAsync(Probe(catalog, results));

        ExternalToolServerSnapshot server = results.Read().Servers.ShouldHaveSingleItem();
        server.Status.ShouldBe(ExternalToolServerStatus.Unreachable);
        server.FailureKind.ShouldBe(ExternalToolFailureKind.Timeout);
        server.MissingTools.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_server_whose_probe_throws_is_recorded_as_unreachable_for_another_reason()
    {
        ExternalToolsProbeResults results = new(_options);
        FakeMcpServerCatalog catalog = new FakeMcpServerCatalog().Throwing(ExternalToolsSettings.Server, new JsonException("bad payload"));

        await RunAsync(Probe(catalog, results));

        ExternalToolServerSnapshot server = results.Read().Servers.ShouldHaveSingleItem();
        server.Status.ShouldBe(ExternalToolServerStatus.Unreachable);
        server.FailureKind.ShouldBe(ExternalToolFailureKind.Other);
    }

    private ExternalToolsStartupProbe Probe(FakeMcpServerCatalog catalog, ExternalToolsProbeResults results) =>
        new(catalog, results, _options, _clock, NullLogger<ExternalToolsStartupProbe>.Instance);

    private static async Task<Task> RunAsync(ExternalToolsStartupProbe probe)
    {
        await probe.StartAsync(TestContext.Current.CancellationToken);
        Task running = probe.ExecuteTask ?? throw new InvalidOperationException("The probe did not start.");
        await running.WaitAsync(TestContext.Current.CancellationToken);
        return running;
    }
}
