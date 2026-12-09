using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReqMapper.Infrastructure.Ai;
using ReqMapper.Infrastructure.Ai.Middleware;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Tests.Ai;

/// <summary>Builds the real registry, chains and probe parts over a fake network.</summary>
internal static class LlmTestKit
{
    public const string AgentName = "TestAgent";
    public const string PrimaryHost = "primary.example.test";
    public const string SecondaryHost = "secondary.example.test";

    public static IOptions<LlmOptions> OptionsOf(LlmSettings settings) => Microsoft.Extensions.Options.Options.Create(settings.Bind());

    public static LlmEndpointRegistry Registry(LlmSettings settings, HttpMessageHandler handler, StubHttpClientFactory? factory = null, TimeProvider? time = null) =>
        new(OptionsOf(settings), factory ?? new StubHttpClientFactory(handler), time ?? TimeProvider.System);

    /// <summary>The default chain of the settings (primary, then secondary) as a fallback client over the fake network.</summary>
    public static FallbackChatClient DefaultChain(
        LlmSettings settings, HttpMessageHandler handler, CapturingLogger<FallbackChatClient>? logger = null, TimeProvider? time = null)
    {
        LlmOptions options = settings.Bind();
        LlmRouteOptions route = options.Default ?? throw new InvalidOperationException("The settings have no default route.");

        return new FallbackChatClient(
            LlmChatClientFactory.DefaultChainName,
            AgentName,
            Registry(settings, handler, time: time).BuildChain(route),
            options.Resilience.MaxRetriesPerEndpoint,
            logger is null ? NullLogger<FallbackChatClient>.Instance : logger);
    }

    /// <summary>Valid settings without SDK retries, so a failing status reaches the fallback client at once.</summary>
    public static LlmSettings NoSdkRetries() => LlmSettings.Valid().With("Llm:Resilience:MaxRetriesPerEndpoint", "0");
}
