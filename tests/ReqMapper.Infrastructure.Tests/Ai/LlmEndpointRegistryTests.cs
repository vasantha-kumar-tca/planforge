using System.ClientModel;
using System.Net;
using Microsoft.Extensions.AI;
using ReqMapper.Infrastructure.Ai;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Tests.Ai;

public sealed class LlmEndpointRegistryTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static LlmRouteOptions DefaultRoute(LlmSettings settings) =>
        settings.Bind().Default ?? throw new InvalidOperationException("No default route.");

    [Fact]
    public async Task The_base_url_model_and_key_of_an_endpoint_reach_the_network()
    {
        var handler = new StubHttpHandler(_ => Reply.Chat("ok"));
        LlmEndpointRegistry registry = LlmTestKit.Registry(LlmSettings.Valid(), handler);
        LlmChainEntry primary = registry.BuildChain(DefaultRoute(LlmSettings.Valid()))[0];

        await primary.Client.GetResponseAsync("hello", cancellationToken: Cancellation);

        RecordedRequest request = handler.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.ShouldBe(new Uri(LlmSettings.PrimaryBaseUrl + "chat/completions"));
        request.Authorization.ShouldBe($"Bearer {LlmSettings.PrimaryKey}");
        request.Body.ShouldContain("\"model\":\"primary-model\"");
    }

    [Fact]
    public async Task Every_endpoint_of_a_chain_is_built_the_same_way_with_its_own_url_key_and_model()
    {
        var handler = new StubHttpHandler(_ => Reply.Chat("ok"));
        LlmEndpointRegistry registry = LlmTestKit.Registry(LlmSettings.Valid(), handler);

        IReadOnlyList<LlmChainEntry> chain = registry.BuildChain(DefaultRoute(LlmSettings.Valid()));
        foreach (LlmChainEntry entry in chain)
        {
            await entry.Client.GetResponseAsync("hello", cancellationToken: Cancellation);
        }

        chain.Select(entry => entry.EndpointName).ShouldBe(["Primary", "Secondary"]);
        RecordedRequest[] requests = [.. handler.Requests];
        requests[1].Uri.Host.ShouldBe(LlmTestKit.SecondaryHost);
        requests[1].Authorization.ShouldBe($"Bearer {LlmSettings.SecondaryKey}");
        requests[1].Body.ShouldContain("\"model\":\"secondary-model\"");
    }

    [Fact]
    public async Task A_model_named_by_the_route_wins_over_the_endpoint_model()
    {
        LlmSettings settings = LlmSettings.Valid().With("Llm:Default:Model", "route-model");
        var handler = new StubHttpHandler(_ => Reply.Chat("ok"));
        LlmChainEntry primary = LlmTestKit.Registry(settings, handler).BuildChain(DefaultRoute(settings))[0];

        await primary.Client.GetResponseAsync("hello", cancellationToken: Cancellation);

        primary.Model.ShouldBe("route-model");
        handler.Requests.Single().Body.ShouldContain("\"model\":\"route-model\"");
    }

    [Fact]
    public void The_chain_carries_the_tool_calling_capability_of_each_endpoint()
    {
        LlmSettings settings = LlmSettings.Valid().With("Llm:Endpoints:Secondary:ToolCalling", "false");
        var handler = new StubHttpHandler(_ => Reply.Chat("ok"));

        IReadOnlyList<LlmChainEntry> chain = LlmTestKit.Registry(settings, handler).BuildChain(DefaultRoute(settings));

        chain.Select(entry => entry.ToolCalling).ShouldBe([true, false]);
    }

    [Fact]
    public async Task Every_endpoint_sends_through_the_named_Llm_http_client()
    {
        var handler = new StubHttpHandler(_ => Reply.Chat("ok"));
        var factory = new StubHttpClientFactory(handler);
        LlmEndpointRegistry registry = LlmTestKit.Registry(LlmSettings.Valid(), handler, factory);

        IReadOnlyList<LlmChainEntry> chain = registry.BuildChain(DefaultRoute(LlmSettings.Valid()));
        await chain[0].Client.GetResponseAsync("hello", cancellationToken: Cancellation);

        factory.RequestedNames.ShouldBe(["Llm", "Llm"]);
    }

    [Fact]
    public async Task A_transient_status_followed_by_success_is_retried_on_the_same_endpoint_within_the_budget()
    {
        int calls = 0;
        var handler = new StubHttpHandler(_ => ++calls == 1 ? Reply.Status(HttpStatusCode.ServiceUnavailable) : Reply.Chat("recovered"));
        LlmChainEntry primary = LlmTestKit.Registry(LlmSettings.Valid(), handler).BuildChain(DefaultRoute(LlmSettings.Valid()))[0];

        ChatResponse response = await primary.Client.GetResponseAsync("hello", cancellationToken: Cancellation);

        response.Text.ShouldBe("recovered");
        handler.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(2);
    }

    [Fact]
    public async Task The_sdk_stops_retrying_after_the_configured_number_of_retries()
    {
        var handler = new StubHttpHandler(_ => Reply.Status(HttpStatusCode.ServiceUnavailable));
        LlmSettings settings = LlmSettings.Valid().With("Llm:Resilience:MaxRetriesPerEndpoint", "1");
        LlmChainEntry primary = LlmTestKit.Registry(settings, handler).BuildChain(DefaultRoute(settings))[0];

        ClientResultException error = await Should.ThrowAsync<ClientResultException>(
            async () => await primary.Client.GetResponseAsync("hello", cancellationToken: Cancellation));

        error.Status.ShouldBe((int)HttpStatusCode.ServiceUnavailable);
        handler.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(2);
    }

    [Fact]
    public async Task The_probe_client_uses_the_endpoint_model_and_never_retries()
    {
        var handler = new StubHttpHandler(_ => Reply.Status(HttpStatusCode.ServiceUnavailable));
        IChatClient probe = LlmTestKit.Registry(LlmSettings.Valid(), handler).CreateProbeClient("Secondary");

        await Should.ThrowAsync<ClientResultException>(async () => await probe.GetResponseAsync("hello", cancellationToken: Cancellation));

        RecordedRequest request = handler.Requests.Single();
        request.Uri.Host.ShouldBe(LlmTestKit.SecondaryHost);
        request.Body.ShouldContain("\"model\":\"secondary-model\"");
    }
}
