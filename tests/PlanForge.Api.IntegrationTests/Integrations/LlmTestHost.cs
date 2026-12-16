using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PlanForge.Infrastructure.Ai;

namespace PlanForge.Api.IntegrationTests.Integrations;

/// <summary>
/// Starts the real API with LLM endpoints configured the way user secrets would, over a fake network so
/// no endpoint is ever called.
/// </summary>
internal static class LlmTestHost
{
    public const string PrimaryKey = "primary-secret-key-value";
    public const string SecondaryKey = "secondary-secret-key-value";
    public const string PrimaryHost = "primary.example.test";
    public const string SecondaryHost = "secondary.example.test";

    /// <summary>Two endpoints with one profile each (Fast, Reasoning), a default chain Fast then Reasoning, and an explicit RequirementsAnalyst route.
    /// Layered over the checked-in <c>Llm:Agents</c> in appsettings.json, which also routes SolutionArchitect, TaskDecomposer, ResourceMatcher and GapRiskReviewer.</summary>
    public static Dictionary<string, string?> ValidSettings() => new()
    {
        ["Llm:Endpoints:Primary:BaseUrl"] = $"https://{PrimaryHost}/v1/",
        ["Llm:Endpoints:Primary:ApiKey"] = PrimaryKey,
        ["Llm:Endpoints:Secondary:BaseUrl"] = $"https://{SecondaryHost}/v1/",
        ["Llm:Endpoints:Secondary:ApiKey"] = SecondaryKey,
        ["Llm:Models:Fast:Endpoint"] = "Primary",
        ["Llm:Models:Fast:ModelId"] = "primary-model",
        ["Llm:Models:Fast:ToolCalling"] = "true",
        ["Llm:Models:Reasoning:Endpoint"] = "Secondary",
        ["Llm:Models:Reasoning:ModelId"] = "secondary-model",
        ["Llm:Models:Reasoning:ToolCalling"] = "true",
        ["Llm:Default:Model"] = "Fast",
        ["Llm:Default:Fallbacks:0"] = "Reasoning",
        ["Llm:Agents:RequirementsAnalyst:Model"] = "Reasoning",
    };

    /// <summary>
    /// A host with these settings. They are host settings (not an added configuration source) because the
    /// composition root reads <c>Llm</c> while it builds the service collection, before sources added later exist.
    /// </summary>
    public static WebApplicationFactory<Program> With(
        PlanForgeApiFactory factory, Dictionary<string, string?> settings, HttpMessageHandler? network = null) =>
        factory.WithWebHostBuilder(builder =>
        {
            foreach ((string key, string? value) in settings)
            {
                builder.UseSetting(key, value);
            }

            if (network is not null)
            {
                builder.ConfigureTestServices(services =>
                    services.AddHttpClient(LlmServiceCollectionExtensions.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => network));
            }
        });

    /// <summary>Waits until the host's startup probe has finished.</summary>
    public static async Task WaitForProbeAsync(WebApplicationFactory<Program> host) =>
        await host.Services.GetRequiredService<LlmEndpointProbeResults>().Completion
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
}

/// <summary>One request that reached the fake network.</summary>
internal sealed record RecordedLlmRequest(string Host, int Port, string BearerToken, string Body);

/// <summary>The fake network: answers per host, or never.</summary>
internal sealed class FakeLlmNetwork(Func<string, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public FakeLlmNetwork(Func<string, HttpStatusCode> statusOfHost)
        : this((host, _) => Task.FromResult(Answer(statusOfHost(host))))
    {
    }

    /// <summary>Every request seen so far, with the pieces tests assert on (never the key of a checked-in file).</summary>
    public ConcurrentQueue<RecordedLlmRequest> Requests { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Enqueue(new RecordedLlmRequest(
            request.RequestUri?.Host ?? string.Empty, request.RequestUri?.Port ?? 0, request.Headers.Authorization?.Parameter ?? string.Empty, body));

        return await respond(request.RequestUri?.Host ?? string.Empty, cancellationToken);
    }

    private static HttpResponseMessage Answer(HttpStatusCode status) => status == HttpStatusCode.OK
        ? new HttpResponseMessage(status)
        {
            Content = new StringContent(
                """{"id":"c","object":"chat.completion","created":1,"model":"m","choices":[{"index":0,"message":{"role":"assistant","content":"pong"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}""",
                System.Text.Encoding.UTF8,
                "application/json"),
        }
        : new HttpResponseMessage(status)
        {
            Content = new StringContent("""{"error":{"message":"the secret body that must never be shown"}}""", System.Text.Encoding.UTF8, "application/json"),
        };
}
