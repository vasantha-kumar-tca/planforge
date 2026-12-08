using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using ReqMapper.Infrastructure.Agents.ExternalTools;

namespace ReqMapper.Infrastructure.Tests.Agents.ExternalTools;

public sealed class ExternalToolsStartupProbeTests
{
    [Fact]
    public async Task A_catalog_that_throws_is_reported_and_the_probe_still_reaches_the_next_server()
    {
        FakeMcpServerCatalog catalog = new FakeMcpServerCatalog()
            .Throwing("First", new JsonException("bad payload"))
            .Serving("Second", new McpServerSession([], () => ValueTask.CompletedTask));
        using ExternalToolsStartupProbe probe = new(catalog, NullLogger<ExternalToolsStartupProbe>.Instance);

        await probe.StartAsync(TestContext.Current.CancellationToken);
        Task running = probe.ExecuteTask ?? throw new InvalidOperationException("The probe did not start.");
        await running.WaitAsync(TestContext.Current.CancellationToken);

        catalog.Connected.ShouldBe(["First", "Second"]);
        running.IsCompletedSuccessfully.ShouldBeTrue();
    }
}
