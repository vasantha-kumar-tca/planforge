using System.Text;
using Microsoft.Extensions.Configuration;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Tests.Ai;

public sealed class LlmOptionsBindingTests
{
    // The shape of ADR 0010's example, with keys added and the resilience values changed from the defaults.
    private const string AdrExample = """
        {
          "Llm": {
            "Endpoints": {
              "DeepSeek": { "BaseUrl": "https://api.deepseek.com", "ApiKey": "k1", "Model": "deepseek-chat", "StructuredOutput": "JsonObject", "ToolCalling": true },
              "Gemini":   { "BaseUrl": "https://generativelanguage.googleapis.com/v1beta/openai/", "ApiKey": "k2", "Model": "gemini-flash-latest", "StructuredOutput": "JsonSchema", "ToolCalling": true },
              "LiteLlm":  { "BaseUrl": "http://localhost:4000/v1", "ApiKey": "k3", "Model": "analyst-fast", "StructuredOutput": "JsonObject", "ToolCalling": false }
            },
            "Default": { "Endpoint": "Gemini", "Fallbacks": [ { "Endpoint": "DeepSeek" }, { "Endpoint": "LiteLlm", "Model": "analyst-slow" } ] },
            "Agents": {
              "RequirementsAnalyst": { "Endpoint": "DeepSeek", "Fallbacks": [ { "Endpoint": "Gemini" } ] },
              "SolutionArchitect":   { "Endpoint": "Gemini", "Model": "gemini-pro-latest", "Fallbacks": [ { "Endpoint": "DeepSeek" } ] }
            },
            "Resilience": { "MaxRetriesPerEndpoint": 3, "AttemptTimeout": "00:01:30" },
            "StartupProbe": { "Timeout": "00:00:20" }
          }
        }
        """;

    private static LlmOptions Bind(string json)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(json));
        IConfiguration configuration = new ConfigurationBuilder().AddJsonStream(stream).Build();

        return configuration.GetSection(LlmOptions.SectionName).Get<LlmOptions>() ?? new LlmOptions();
    }

    [Fact]
    public void The_fallbacks_of_the_adr_example_bind_in_order()
    {
        LlmOptions options = Bind(AdrExample);

        options.Default.ShouldNotBeNull();
        options.Default.Endpoint.ShouldBe("Gemini");
        options.Default.Fallbacks.Select(fallback => fallback.Endpoint).ShouldBe(["DeepSeek", "LiteLlm"]);
        options.Default.Fallbacks[1].Model.ShouldBe("analyst-slow");
        options.Agents["SolutionArchitect"].Model.ShouldBe("gemini-pro-latest");
        options.Agents["SolutionArchitect"].Fallbacks.Single().Endpoint.ShouldBe("DeepSeek");
    }

    [Fact]
    public void The_endpoints_of_the_adr_example_bind_with_their_capabilities()
    {
        LlmOptions options = Bind(AdrExample);

        options.Endpoints.Keys.ShouldBe(["DeepSeek", "Gemini", "LiteLlm"], ignoreOrder: true);
        options.Endpoints["DeepSeek"].StructuredOutput.ShouldBe(StructuredOutputSupport.JsonObject);
        options.Endpoints["Gemini"].StructuredOutput.ShouldBe(StructuredOutputSupport.JsonSchema);
        options.Endpoints["LiteLlm"].ToolCalling.ShouldBeFalse();
        options.Endpoints["Gemini"].BaseUrl.ShouldBe(new Uri("https://generativelanguage.googleapis.com/v1beta/openai/"));
    }

    [Fact]
    public void Endpoint_names_are_matched_without_regard_to_case()
    {
        Bind(AdrExample).Endpoints.ContainsKey("gemini").ShouldBeTrue();
    }

    [Fact]
    public void The_resilience_and_probe_values_bind()
    {
        LlmOptions options = Bind(AdrExample);

        options.Resilience.MaxRetriesPerEndpoint.ShouldBe(3);
        options.Resilience.AttemptTimeout.ShouldBe(TimeSpan.FromSeconds(90));
        options.StartupProbe.Timeout.ShouldBe(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void Absent_resilience_and_probe_sections_give_the_defaults()
    {
        LlmOptions options = Bind("""{ "Llm": { } }""");

        options.Resilience.MaxRetriesPerEndpoint.ShouldBe(2);
        options.Resilience.AttemptTimeout.ShouldBe(TimeSpan.FromSeconds(120));
        options.StartupProbe.Timeout.ShouldBe(TimeSpan.FromSeconds(15));
        options.IsConfigured.ShouldBeFalse();
    }

    [Fact]
    public void The_example_file_for_user_secrets_holds_no_key_and_is_valid_once_every_key_is_set()
    {
        string path = Path.Combine(RepositoryRoot(), "docs", "setup", "llm-user-secrets.example.json");

        LlmOptions example = BindFile(path, []);
        example.Endpoints.ShouldNotBeEmpty();
        example.Endpoints.Values.ShouldAllBe(endpoint => string.IsNullOrEmpty(endpoint.ApiKey), "The example must not contain a key.");

        Dictionary<string, string?> keys = example.Endpoints.Keys.ToDictionary(name => $"Llm:Endpoints:{name}:ApiKey", _ => (string?)"a-test-key");
        LlmOptions withKeys = BindFile(path, keys);

        new LlmOptionsValidator().Validate(null, withKeys).Failed.ShouldBeFalse();
    }

    private static LlmOptions BindFile(string path, Dictionary<string, string?> overrides) =>
        new ConfigurationBuilder()
            .AddJsonFile(path)
            .AddInMemoryCollection(overrides)
            .Build()
            .GetSection(LlmOptions.SectionName)
            .Get<LlmOptions>() ?? new LlmOptions();

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ReqMapper.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root (ReqMapper.slnx) was not found above the test output.");
    }
}
