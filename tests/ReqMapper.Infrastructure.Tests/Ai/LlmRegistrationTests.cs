using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Application.Contracts.Models.Integrations;
using ReqMapper.Application.Contracts.Services.Integrations;
using ReqMapper.Infrastructure.Ai;
using ReqMapper.Infrastructure.Ai.Middleware;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Tests.Ai;

public sealed class LlmRegistrationTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // A host registers IConfiguration itself; options binding reads it.
    private static ServiceCollection NewServices(LlmSettings settings)
    {
        IConfiguration configuration = settings.ToConfiguration();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton(configuration);
        services.AddReqMapperLlm(configuration);

        return services;
    }

    private static ServiceProvider Build(LlmSettings settings, StubHttpHandler? network = null)
    {
        ServiceCollection services = NewServices(settings);

        if (network is not null)
        {
            services.AddHttpClient(LlmServiceCollectionExtensions.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => network);
        }

        return services.BuildServiceProvider(validateScopes: true);
    }

    [Fact]
    public async Task An_agent_with_a_route_gets_its_own_keyed_client_and_the_others_use_the_default()
    {
        var network = new StubHttpHandler(_ => Reply.Chat("ok"));
        await using ServiceProvider provider = Build(LlmSettings.Valid(), network);

        IChatClient analyst = provider.GetRequiredKeyedService<IChatClient>(AgentNames.RequirementsAnalyst);
        IChatClient fallbackForOthers = provider.GetRequiredService<IChatClient>();
        await analyst.GetResponseAsync("hello", cancellationToken: Cancellation);
        await fallbackForOthers.GetResponseAsync("hello", cancellationToken: Cancellation);

        // The analyst's route starts at the Reasoning profile (Secondary endpoint); the default chain starts at Fast (Primary).
        network.Requests.Select(request => request.Uri.Host).ShouldBe([LlmTestKit.SecondaryHost, LlmTestKit.PrimaryHost]);
        analyst.ShouldNotBeSameAs(fallbackForOthers);
    }

    [Fact]
    public void Every_agent_in_the_catalog_gets_a_keyed_client_whether_or_not_it_has_a_route()
    {
        using ServiceProvider provider = Build(LlmSettings.Valid());

        foreach (AgentDescriptor agent in AgentCatalog.All)
        {
            provider.GetKeyedService<IChatClient>(agent.Name).ShouldNotBeNull(agent.Name);
        }
    }

    [Fact]
    public async Task An_agent_without_a_route_answers_through_the_default_chain()
    {
        var network = new StubHttpHandler(_ => Reply.Chat("ok"));
        await using ServiceProvider provider = Build(LlmSettings.Valid(), network);

        IChatClient decomposer = provider.GetRequiredKeyedService<IChatClient>(AgentNames.TaskDecomposer);
        await decomposer.GetResponseAsync("hello", cancellationToken: Cancellation);

        network.Requests.Select(request => request.Uri.Host).ShouldBe([LlmTestKit.PrimaryHost]);
    }

    [Fact]
    public void Logging_and_telemetry_wrap_the_fallback_client_once_and_never_a_profile_client()
    {
        using ServiceProvider provider = Build(LlmSettings.Valid());
        IChatClient client = provider.GetRequiredService<IChatClient>();

        client.ShouldBeOfType<OpenTelemetryChatClient>();
        client.GetService<LoggingChatClient>().ShouldNotBeNull();
        FallbackChatClient chain = client.GetService<FallbackChatClient>().ShouldNotBeNull();

        chain.GetService<OpenTelemetryChatClient>().ShouldBeNull();
        chain.GetService<LoggingChatClient>().ShouldBeNull();
        var registry = provider.GetRequiredService<LlmEndpointRegistry>();
        LlmRouteOptions route = provider.GetRequiredService<IOptions<LlmOptions>>().Value.Default.ShouldNotBeNull();
        registry.BuildChain(route).ShouldAllBe(entry =>
            entry.Client.GetService(typeof(OpenTelemetryChatClient), null) == null && entry.Client.GetService(typeof(LoggingChatClient), null) == null);
    }

    [Fact]
    public void When_the_llm_is_not_configured_no_chat_client_is_registered_but_the_status_and_health_are()
    {
        ServiceCollection services = NewServices(LlmSettings.NotConfigured());

        services.ShouldNotContain(descriptor => descriptor.ServiceType == typeof(IChatClient));
        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        provider.GetService<IChatClient>().ShouldBeNull();
        provider.GetRequiredService<ILlmEndpointStatusReader>().Read().State.ShouldBe(LlmProbeState.NotConfigured);
        provider.GetServices<IHostedService>().ShouldContain(service => service is LlmEndpointProbe);
    }

    [Fact]
    public void The_checked_in_shape_without_any_key_starts_but_registers_no_chat_client_and_reports_not_configured()
    {
        LlmSettings settings = LlmSettings.Valid().Without("Llm:Endpoints:Primary:ApiKey").Without("Llm:Endpoints:Secondary:ApiKey");
        ServiceCollection services = NewServices(settings);

        services.ShouldNotContain(descriptor => descriptor.ServiceType == typeof(IChatClient));
        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        provider.GetRequiredService<IOptions<LlmOptions>>().Value.IsConfigured.ShouldBeFalse();
        provider.GetRequiredService<ILlmEndpointStatusReader>().Read().State.ShouldBe(LlmProbeState.NotConfigured);
    }

    [Fact]
    public async Task The_health_check_is_registered_and_polling_it_sends_no_request()
    {
        var network = new StubHttpHandler(_ => Reply.Chat("never"));
        await using ServiceProvider provider = Build(LlmSettings.Valid(), network);
        HealthCheckService health = provider.GetRequiredService<HealthCheckService>();

        for (int poll = 0; poll < 3; poll++)
        {
            HealthReport report = await health.CheckHealthAsync(cancellationToken: Cancellation);

            report.Entries.ShouldContainKey("llm");
        }

        network.Requests.ShouldBeEmpty();
    }

    [Fact]
    public void Invalid_options_fail_with_a_message_naming_the_setting()
    {
        using ServiceProvider provider = Build(LlmSettings.Valid().Without("Llm:Endpoints:Primary:ApiKey"));

        OptionsValidationException error = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<LlmOptions>>().Value);

        error.Message.ShouldContain("Llm:Endpoints:Primary:ApiKey is required");
        error.Message.ShouldNotContain(LlmSettings.SecondaryKey);
    }
}
