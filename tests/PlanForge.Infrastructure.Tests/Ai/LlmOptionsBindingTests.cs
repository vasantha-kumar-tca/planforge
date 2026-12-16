using System.Text;
using Microsoft.Extensions.Configuration;
using PlanForge.Infrastructure.Ai.Options;

namespace PlanForge.Infrastructure.Tests.Ai;

public sealed class LlmOptionsBindingTests
{
    // The shape of ADR 0030's example, with a key added and the resilience values changed from the defaults.
    private const string AdrExample = """
        {
          "Llm": {
            "Endpoints": { "LiteLlm": { "BaseUrl": "http://127.0.0.1:4000/v1", "ApiKey": "k1" } },
            "Models": {
              "Fast":      { "Endpoint": "LiteLlm", "ModelId": "planner-fast",      "StructuredOutput": "JsonObject", "ToolCalling": true },
              "Reasoning": { "Endpoint": "LiteLlm", "ModelId": "planner-reasoning", "StructuredOutput": "JsonSchema", "ToolCalling": false }
            },
            "Default": { "Model": "Fast", "Fallbacks": [ "Reasoning" ] },
            "Agents": { "SolutionArchitect": { "Model": "Reasoning", "Fallbacks": [ "Fast" ] } },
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
    public void The_fallbacks_of_the_adr_example_bind_as_profile_names_in_order()
    {
        LlmOptions options = Bind(AdrExample);

        options.Default.ShouldNotBeNull();
        options.Default.Model.ShouldBe("Fast");
        options.Default.Fallbacks.ShouldBe(["Reasoning"]);
        options.Agents["SolutionArchitect"].Model.ShouldBe("Reasoning");
        options.Agents["SolutionArchitect"].Fallbacks.ShouldBe(["Fast"]);
    }

    [Fact]
    public void The_endpoint_and_profiles_of_the_adr_example_bind_with_their_capabilities()
    {
        LlmOptions options = Bind(AdrExample);

        options.Endpoints.Keys.ShouldBe(["LiteLlm"]);
        options.Endpoints["LiteLlm"].BaseUrl.ShouldBe(new Uri("http://127.0.0.1:4000/v1"));
        options.Models.Keys.ShouldBe(["Fast", "Reasoning"], ignoreOrder: true);
        options.Models["Fast"].Endpoint.ShouldBe("LiteLlm");
        options.Models["Fast"].ModelId.ShouldBe("planner-fast");
        options.Models["Fast"].StructuredOutput.ShouldBe(StructuredOutputSupport.JsonObject);
        options.Models["Fast"].ToolCalling.ShouldBeTrue();
        options.Models["Reasoning"].StructuredOutput.ShouldBe(StructuredOutputSupport.JsonSchema);
        options.Models["Reasoning"].ToolCalling.ShouldBeFalse();
    }

    [Fact]
    public void The_adr_example_is_valid()
    {
        new LlmOptionsValidator().Validate(null, Bind(AdrExample)).Failed.ShouldBeFalse();
    }

    [Fact]
    public void Endpoint_and_profile_names_are_matched_without_regard_to_case()
    {
        LlmOptions options = Bind(AdrExample);

        options.Endpoints.ContainsKey("litellm").ShouldBeTrue();
        options.Models.ContainsKey("fast").ShouldBeTrue();
    }

    [Fact]
    public void A_profile_omitting_capabilities_gets_json_schema_and_no_tool_calling()
    {
        LlmOptions options = Bind("""{ "Llm": { "Models": { "Plain": { "Endpoint": "E", "ModelId": "m" } } } }""");

        options.Models["Plain"].StructuredOutput.ShouldBe(StructuredOutputSupport.JsonSchema);
        options.Models["Plain"].ToolCalling.ShouldBeFalse();
    }

    [Fact]
    public void The_llm_is_configured_only_when_an_endpoint_has_a_key()
    {
        LlmOptions withKey = Bind(AdrExample);
        LlmOptions withoutKey = Bind(AdrExample.Replace(", \"ApiKey\": \"k1\"", string.Empty, StringComparison.Ordinal));

        withKey.IsConfigured.ShouldBeTrue();
        withoutKey.IsConfigured.ShouldBeFalse();
        withoutKey.HasShape.ShouldBeTrue();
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
        options.HasShape.ShouldBeFalse();
    }
}
