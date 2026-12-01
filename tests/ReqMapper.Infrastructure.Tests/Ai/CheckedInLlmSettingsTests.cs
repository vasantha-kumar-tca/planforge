using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Infrastructure.Ai;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Tests.Ai;

/// <summary>
/// ADR 0030: everything except the API key is checked in. These tests bind the real
/// <c>src/App/ReqMapper.Api/appsettings.json</c>, so a wrong profile name or chain fails here and not at first start.
/// </summary>
public sealed class CheckedInLlmSettingsTests
{
    private const string KeySetting = "Llm:Endpoints:LiteLlm:ApiKey";
    private const string TestKey = "test-virtual-key-value";
    private const string ComposeBaseUrl = "http://litellm:4000/v1";

    private static string CheckedInFile(string name) => Path.Combine(AppContext.BaseDirectory, "CheckedIn", name);

    private static IConfigurationBuilder CheckedInSettings() =>
        new ConfigurationBuilder().AddJsonFile(CheckedInFile("appsettings.json"), optional: false);

    private static LlmOptions Bind(IConfiguration configuration) =>
        configuration.GetSection(LlmOptions.SectionName).Get<LlmOptions>() ?? new LlmOptions();

    private static LlmOptions CheckedInWithKey() =>
        Bind(CheckedInSettings().AddInMemoryCollection(new Dictionary<string, string?> { [KeySetting] = TestKey }).Build());

    private static IEnumerable<string> AllValues(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(property => AllValues(property.Value)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(AllValues),
        _ => [element.ToString()],
    };

    [Fact]
    public void The_checked_in_settings_alone_are_a_valid_shape_that_is_not_configured()
    {
        LlmOptions options = Bind(CheckedInSettings().Build());

        options.HasShape.ShouldBeTrue();
        options.IsConfigured.ShouldBeFalse();
        new LlmOptionsValidator().Validate(null, options).Failed.ShouldBeFalse();
    }

    [Fact]
    public void The_checked_in_settings_plus_only_the_api_key_are_configured_and_valid()
    {
        LlmOptions options = CheckedInWithKey();

        options.IsConfigured.ShouldBeTrue();
        new LlmOptionsValidator().Validate(null, options).Failed.ShouldBeFalse();
    }

    [Fact]
    public void On_the_host_the_proxy_is_called_on_loopback_port_4000()
    {
        CheckedInWithKey().Endpoints["LiteLlm"].BaseUrl.ShouldBe(new Uri("http://127.0.0.1:4000/v1"));
    }

    [Fact]
    public void The_default_chain_is_fast_then_reasoning_and_the_four_reasoning_agents_reverse_it()
    {
        LlmOptions options = CheckedInWithKey();
        string[] reasoningAgents = [AgentNames.SolutionArchitect, AgentNames.TaskDecomposer, AgentNames.ResourceMatcher, AgentNames.GapRiskReviewer];

        options.Default.ShouldNotBeNull();
        LlmUsage.ProfilesOf(options.Default).ShouldBe(["Fast", "Reasoning"]);
        foreach (string agent in reasoningAgents)
        {
            LlmUsage.ProfilesOf(options.Agents[agent]).ShouldBe(["Reasoning", "Fast"], agent);
        }

        options.Agents.Keys.ShouldBe(reasoningAgents, ignoreOrder: true);
    }

    [Fact]
    public void Both_profiles_sit_on_the_one_endpoint_and_both_accept_tools_and_json_object_output()
    {
        LlmOptions options = CheckedInWithKey();

        options.Models["Fast"].Endpoint.ShouldBe("LiteLlm");
        options.Models["Fast"].ToolCalling.ShouldBeTrue();
        options.Models["Reasoning"].Endpoint.ShouldBe("LiteLlm");
        options.Models["Reasoning"].ToolCalling.ShouldBeTrue();
        LlmUsage.UsedProfiles(options).ShouldBe(["Fast", "Reasoning"]);
        LlmUsage.UsedEndpoints(options).ShouldBe(["LiteLlm"]);
    }

    [Fact]
    public void Each_agent_chain_resolves_to_its_own_model_ids_through_the_registry()
    {
        LlmOptions options = CheckedInWithKey();
        var registry = new LlmEndpointRegistry(Options.Create(options), new StubHttpClientFactory(new StubHttpHandler(_ => new HttpResponseMessage())), TimeProvider.System);

        IReadOnlyList<LlmChainEntry> solutionArchitect = registry.BuildChain(options.Agents[AgentNames.SolutionArchitect]);
        IReadOnlyList<LlmChainEntry> defaultChain = registry.BuildChain(options.Default.ShouldNotBeNull());

        solutionArchitect.Select(entry => (entry.ProfileName, entry.Model)).ShouldBe([("Reasoning", "planner-reasoning"), ("Fast", "planner-fast")]);
        defaultChain.Select(entry => (entry.ProfileName, entry.Model)).ShouldBe([("Fast", "planner-fast"), ("Reasoning", "planner-reasoning")]);
        defaultChain.ShouldAllBe(entry => entry.EndpointName == "LiteLlm");
    }

    [Fact]
    public void Every_agent_that_calls_tools_has_a_tool_calling_profile_in_the_chain_it_uses()
    {
        LlmOptions options = CheckedInWithKey();

        foreach (AgentDescriptor agent in AgentCatalog.All.Where(agent => agent.RequiresToolCalling))
        {
            LlmRouteOptions route = options.Agents.TryGetValue(agent.Name, out LlmRouteOptions? own) ? own : options.Default.ShouldNotBeNull();

            LlmUsage.ProfilesOf(route).Any(profile => options.Models[profile].ToolCalling).ShouldBeTrue(agent.Name);
        }
    }

    [Fact]
    public void Compose_overrides_only_the_base_url_and_the_key_and_the_result_is_valid()
    {
        // compose.yaml and .env.llm set Llm__Endpoints__LiteLlm__{BaseUrl,ApiKey}; the environment provider maps them to these keys.
        IConfiguration configuration = CheckedInSettings().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Llm:Endpoints:LiteLlm:BaseUrl"] = ComposeBaseUrl,
            [KeySetting] = TestKey,
        }).Build();

        LlmOptions options = Bind(configuration);

        options.Endpoints["LiteLlm"].BaseUrl.ShouldBe(new Uri(ComposeBaseUrl));
        options.IsConfigured.ShouldBeTrue();
        new LlmOptionsValidator().Validate(null, options).Failed.ShouldBeFalse();
        options.Models.Keys.ShouldBe(["Fast", "Reasoning"], ignoreOrder: true);
    }

    [Fact]
    public void Compose_sets_the_container_base_url_and_reads_the_key_from_the_optional_env_llm_file()
    {
        string compose = File.ReadAllText(CheckedInFile("compose.yaml"));

        compose.ShouldContain($"Llm__Endpoints__LiteLlm__BaseUrl: {ComposeBaseUrl}");
        compose.ShouldContain("path: .env.llm");
        compose.ShouldNotContain("Llm__Endpoints__LiteLlm__ApiKey");
    }

    [Fact]
    public void The_env_example_holds_only_the_key_setting_with_no_value()
    {
        string[] settings = [.. File.ReadAllLines(CheckedInFile("llm.env.example")).Where(line => line.Length > 0 && !line.StartsWith('#'))];

        settings.ShouldBe(["Llm__Endpoints__LiteLlm__ApiKey="]);
    }

    [Fact]
    public void The_checked_in_settings_hold_no_api_key_value()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(CheckedInFile("appsettings.json")));
        JsonElement endpoints = document.RootElement.GetProperty("Llm").GetProperty("Endpoints");

        foreach (JsonProperty endpoint in endpoints.EnumerateObject())
        {
            endpoint.Value.TryGetProperty("ApiKey", out _).ShouldBeFalse(endpoint.Name);
        }

        AllValues(document.RootElement).ShouldNotContain(value => value.StartsWith("sk-", StringComparison.Ordinal));
    }
}
