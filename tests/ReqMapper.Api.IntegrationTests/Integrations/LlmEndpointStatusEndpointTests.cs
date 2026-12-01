using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using ReqMapper.Agents.Abstractions;

namespace ReqMapper.Api.IntegrationTests.Integrations;

public sealed class LlmEndpointStatusEndpointTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    /// <summary>An agent with no <c>Llm:Agents</c> route in appsettings.json, so it gets no keyed chat client.</summary>
    private const string UnroutedAgent = AgentNames.WhatIfParser;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static async Task<(HttpStatusCode Status, string Body)> GetAsync(WebApplicationFactory<Program> host, string path)
    {
        using HttpClient client = host.CreateClient();
        HttpResponseMessage response = await client.GetAsync(new Uri(path, UriKind.Relative), Cancellation);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(Cancellation));
    }

    private static async Task<JsonElement> GetStatusAsync(WebApplicationFactory<Program> host)
    {
        using HttpClient client = host.CreateClient();

        return await client.GetFromJsonAsync<JsonElement>(new Uri("/api/integrations/llm-endpoints", UriKind.Relative), Cancellation);
    }

    private static JsonElement Profile(JsonElement status, string name) =>
        status.GetProperty("endpoints").EnumerateArray().Single(item => item.GetProperty("profile").GetString() == name);

    [Fact]
    public async Task With_the_checked_in_settings_and_no_key_the_app_starts_and_reports_not_configured()
    {
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, []);

        JsonElement status = await GetStatusAsync(host);

        status.GetProperty("probe").GetString().ShouldBe("NotConfigured");
        status.GetProperty("endpoints").GetArrayLength().ShouldBe(0);
        host.Services.GetService<IChatClient>().ShouldBeNull();
    }

    [Fact]
    public async Task One_profile_answering_and_one_failing_start_the_app_and_are_each_reported_with_their_reason()
    {
        var network = new FakeLlmNetwork(host => host == LlmTestHost.PrimaryHost ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable);
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, LlmTestHost.ValidSettings(), network);
        using HttpClient client = host.CreateClient();
        await LlmTestHost.WaitForProbeAsync(host);

        HttpResponseMessage response = await client.GetAsync(new Uri("/api/integrations/llm-endpoints", UriKind.Relative), Cancellation);
        string body = await response.Content.ReadAsStringAsync(Cancellation);
        JsonElement status = JsonElement.Parse(body);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        status.GetProperty("probe").GetString().ShouldBe("Completed");
        JsonElement primary = Profile(status, "Fast");
        primary.GetProperty("endpoint").GetString().ShouldBe("Primary");
        primary.GetProperty("status").GetString().ShouldBe("Reachable");
        primary.GetProperty("model").GetString().ShouldBe("primary-model");
        JsonElement secondary = Profile(status, "Reasoning");
        secondary.GetProperty("status").GetString().ShouldBe("Unreachable");
        secondary.GetProperty("failureKind").GetString().ShouldBe("HttpError");
        secondary.GetProperty("httpStatusCode").GetInt32().ShouldBe(503);
        secondary.GetProperty("reason").GetString().ShouldBe("The endpoint answered HTTP 503; check Llm:Endpoints:Secondary:BaseUrl and Llm:Models:Reasoning:ModelId.");
    }

    [Fact]
    public async Task The_status_never_contains_a_key_a_url_or_a_response_body()
    {
        var network = new FakeLlmNetwork(host => host == LlmTestHost.PrimaryHost ? HttpStatusCode.Unauthorized : HttpStatusCode.OK);
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, LlmTestHost.ValidSettings(), network);
        using HttpClient client = host.CreateClient();
        await LlmTestHost.WaitForProbeAsync(host);

        (HttpStatusCode _, string body) = await GetAsync(host, "/api/integrations/llm-endpoints");

        body.ShouldNotContain(LlmTestHost.PrimaryKey);
        body.ShouldNotContain(LlmTestHost.SecondaryKey);
        body.ShouldNotContain("example.test");
        body.ShouldNotContain("secret body");
        body.ShouldContain("Llm:Endpoints:Primary:ApiKey");
    }

    [Fact]
    public async Task A_probe_that_is_still_waiting_does_not_block_start_and_is_reported_as_running()
    {
        var network = new FakeLlmNetwork(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, LlmTestHost.ValidSettings(), network);

        JsonElement status = await GetStatusAsync(host);

        status.GetProperty("probe").GetString().ShouldBe("Running");
        status.GetProperty("endpoints").EnumerateArray().ShouldAllBe(endpoint => endpoint.GetProperty("status").GetString() == "Pending");
        (HttpStatusCode health, string healthBody) = await GetAsync(host, "/health");
        health.ShouldBe(HttpStatusCode.OK);
        healthBody.ShouldBe("Degraded");
    }

    [Fact]
    public async Task Health_is_degraded_when_one_endpoint_fails_and_the_default_chain_still_has_a_reachable_one()
    {
        var network = new FakeLlmNetwork(host => host == LlmTestHost.SecondaryHost ? HttpStatusCode.GatewayTimeout : HttpStatusCode.OK);
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, LlmTestHost.ValidSettings(), network);
        using HttpClient client = host.CreateClient();
        await LlmTestHost.WaitForProbeAsync(host);

        (HttpStatusCode health, string body) = await GetAsync(host, "/health");

        health.ShouldBe(HttpStatusCode.OK);
        body.ShouldBe("Degraded");
    }

    [Fact]
    public async Task Health_is_unhealthy_when_no_endpoint_of_the_default_chain_is_reachable()
    {
        var network = new FakeLlmNetwork(_ => HttpStatusCode.ServiceUnavailable);
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, LlmTestHost.ValidSettings(), network);
        using HttpClient client = host.CreateClient();
        await LlmTestHost.WaitForProbeAsync(host);

        (HttpStatusCode health, string body) = await GetAsync(host, "/health");

        health.ShouldBe(HttpStatusCode.ServiceUnavailable);
        body.ShouldBe("Unhealthy");
    }

    [Fact]
    public async Task A_configured_app_registers_the_default_and_the_per_agent_chat_clients()
    {
        var network = new FakeLlmNetwork(_ => HttpStatusCode.OK);
        using WebApplicationFactory<Program> host = LlmTestHost.With(factory, LlmTestHost.ValidSettings(), network);
        using HttpClient client = host.CreateClient();

        host.Services.GetService<IChatClient>().ShouldNotBeNull();
        host.Services.GetKeyedService<IChatClient>(AgentNames.RequirementsAnalyst).ShouldNotBeNull();
        // WhatIfParser is deliberately unrouted in appsettings.json (it uses only the default chain).
        // If a route is added for it there, pick another unrouted agent here.
        host.Services.GetKeyedService<IChatClient>(UnroutedAgent).ShouldBeNull();
        await LlmTestHost.WaitForProbeAsync(host);
    }
}
