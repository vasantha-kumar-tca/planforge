using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using PlanForge.Agents.Abstractions;

namespace PlanForge.Api.IntegrationTests.Integrations;

/// <summary>
/// ADR 0030 on the real, checked-in <c>appsettings.json</c>: the tests supply no endpoint, profile or chain,
/// only (at most) the one secret, the way a developer or <c>.env.llm</c> does.
/// </summary>
public sealed class CheckedInLlmSettingsHostTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private const string LiteLlmHost = "127.0.0.1";
    private const string VirtualKey = "virtual-key-for-tests";

    private static Dictionary<string, string?> OnlyTheKey() => new() { ["Llm:Endpoints:LiteLlm:ApiKey"] = VirtualKey };

    private static async Task<JsonElement> GetStatusAsync(WebApplicationFactory<Program> host)
    {
        using HttpClient client = host.CreateClient();

        return await client.GetFromJsonAsync<JsonElement>(new Uri("/api/integrations/llm-endpoints", UriKind.Relative), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task With_only_the_api_key_the_probe_calls_the_loopback_proxy_once_per_profile_with_its_model_id()
    {
        var network = new FakeLlmNetwork(_ => HttpStatusCode.OK);
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, OnlyTheKey(), network);
        using HttpClient client = host.CreateClient();
        await LlmTestHost.WaitForProbeAsync(host);

        network.Requests.Count.ShouldBe(2);
        network.Requests.ShouldAllBe(request => request.Host == LiteLlmHost && request.Port == 4000 && request.BearerToken == VirtualKey);
        network.Requests.ShouldContain(request => request.Body.Contains("planner-fast", StringComparison.Ordinal));
        network.Requests.ShouldContain(request => request.Body.Contains("planner-reasoning", StringComparison.Ordinal));
    }

    [Fact]
    public async Task With_only_the_api_key_the_status_lists_fast_and_reasoning_on_the_litellm_endpoint()
    {
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, OnlyTheKey(), new FakeLlmNetwork(_ => HttpStatusCode.OK));
        using HttpClient client = host.CreateClient();
        await LlmTestHost.WaitForProbeAsync(host);

        JsonElement status = await GetStatusAsync(host);

        status.GetProperty("probe").GetString().ShouldBe("Completed");
        var profiles = status.GetProperty("endpoints").EnumerateArray()
            .Select(item => (item.GetProperty("profile").GetString(), item.GetProperty("endpoint").GetString(), item.GetProperty("model").GetString(), item.GetProperty("status").GetString()))
            .ToList();
        profiles.ShouldBe([("Fast", "LiteLlm", "planner-fast", "Reachable"), ("Reasoning", "LiteLlm", "planner-reasoning", "Reachable")]);
    }

    [Fact]
    public void With_only_the_api_key_the_default_and_the_solution_architect_each_get_a_chat_client()
    {
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, OnlyTheKey(), new FakeLlmNetwork(_ => HttpStatusCode.OK));
        using HttpClient client = host.CreateClient();

        host.Services.GetService<IChatClient>().ShouldNotBeNull();
        host.Services.GetKeyedService<IChatClient>(AgentNames.SolutionArchitect).ShouldNotBeNull();
        host.Services.GetKeyedService<IChatClient>(AgentNames.SolutionArchitect)
            .ShouldNotBeSameAs(host.Services.GetService<IChatClient>());
    }

    [Fact]
    public async Task The_status_of_a_default_start_never_contains_the_key()
    {
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, OnlyTheKey(), new FakeLlmNetwork(_ => HttpStatusCode.Unauthorized));
        using HttpClient client = host.CreateClient();
        await LlmTestHost.WaitForProbeAsync(host);

        string body = await client.GetStringAsync(new Uri("/api/integrations/llm-endpoints", UriKind.Relative), TestContext.Current.CancellationToken);

        body.ShouldNotContain(VirtualKey);
        body.ShouldContain("Llm:Endpoints:LiteLlm:ApiKey");
    }
}
