using Microsoft.Extensions.Options;

namespace ReqMapper.Infrastructure.Tests.Ai;

public sealed class LlmOptionsValidatorTests
{
    private static string[] Failures(LlmSettings settings)
    {
        ValidateOptionsResult result = settings.Validate();
        return result.Failures?.ToArray() ?? [];
    }

    private static void ShouldFailWith(LlmSettings settings, string expectedText)
    {
        string[] failures = Failures(settings);

        failures.ShouldContain(failure => failure.Contains(expectedText, StringComparison.Ordinal), $"Failures were: {string.Join(" | ", failures)}");
    }

    [Fact]
    public void An_empty_configuration_is_valid_because_the_llm_is_not_configured()
    {
        Failures(LlmSettings.NotConfigured()).ShouldBeEmpty();
    }

    [Fact]
    public void A_complete_multi_profile_configuration_with_agent_routes_and_fallbacks_is_valid()
    {
        Failures(LlmSettings.Valid()).ShouldBeEmpty();
    }

    [Fact]
    public void The_shape_without_any_key_is_valid_and_not_configured()
    {
        LlmSettings settings = LlmSettings.Valid().Without("Llm:Endpoints:Primary:ApiKey").Without("Llm:Endpoints:Secondary:ApiKey");

        Failures(settings).ShouldBeEmpty();
        settings.Bind().IsConfigured.ShouldBeFalse();
        settings.Bind().HasShape.ShouldBeTrue();
    }

    [Fact]
    public void A_key_without_a_default_route_is_rejected()
    {
        ShouldFailWith(LlmSettings.Valid().Without("Llm:Default"), "Llm:Default is required when Llm:Endpoints has entries.");
    }

    [Fact]
    public void A_shape_without_a_default_route_is_rejected_even_when_no_key_is_set()
    {
        LlmSettings settings = LlmSettings.Valid()
            .Without("Llm:Endpoints:Primary:ApiKey")
            .Without("Llm:Endpoints:Secondary:ApiKey")
            .Without("Llm:Default");

        ShouldFailWith(settings, "Llm:Default is required");
    }

    [Fact]
    public void Profiles_without_endpoints_are_rejected_with_the_known_endpoints_none()
    {
        LlmSettings settings = LlmSettings.Valid().Without("Llm:Endpoints");

        ShouldFailWith(settings, "Llm:Models:Fast:Endpoint names 'Primary', which is not in Llm:Endpoints (known: none).");
    }

    [Fact]
    public void An_endpoint_without_a_key_that_no_chain_uses_is_valid_when_another_endpoint_has_one()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Endpoints:Spare:BaseUrl", "https://spare.example.test/v1/");

        Failures(settings).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_used_endpoint_without_a_key_is_rejected_when_another_endpoint_has_one_with_the_command_that_sets_it(string? apiKey)
    {
        LlmSettings settings = LlmSettings.Valid().With("Llm:Endpoints:Primary:ApiKey", apiKey);

        ShouldFailWith(settings, "Llm:Endpoints:Primary:ApiKey is required, because a profile in a chain uses endpoint 'Primary'.");
        ShouldFailWith(settings, "dotnet user-secrets set \"Llm:Endpoints:Primary:ApiKey\"");
        ShouldFailWith(settings, "Llm__Endpoints__Primary__ApiKey");
    }

    [Fact]
    public void A_missing_base_url_is_rejected()
    {
        ShouldFailWith(LlmSettings.Valid().Without("Llm:Endpoints:Primary:BaseUrl"), "Llm:Endpoints:Primary:BaseUrl is required.");
    }

    [Theory]
    [InlineData("ftp://primary.example.test/")]
    [InlineData("/relative/path")]
    public void A_base_url_that_is_not_absolute_http_or_https_is_rejected(string baseUrl)
    {
        ShouldFailWith(
            LlmSettings.Valid().With("Llm:Endpoints:Primary:BaseUrl", baseUrl),
            "Llm:Endpoints:Primary:BaseUrl must be an absolute http or https URL.");
    }

    [Fact]
    public void A_profile_naming_an_unknown_endpoint_is_rejected_with_the_known_endpoints()
    {
        ShouldFailWith(
            LlmSettings.Valid().With("Llm:Models:Reasoning:Endpoint", "LiteLLM2"),
            "Llm:Models:Reasoning:Endpoint names 'LiteLLM2', which is not in Llm:Endpoints (known: Primary, Secondary).");
    }

    [Fact]
    public void A_profile_without_an_endpoint_is_rejected()
    {
        ShouldFailWith(LlmSettings.Valid().Without("Llm:Models:Fast:Endpoint"), "Llm:Models:Fast:Endpoint is required.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void A_profile_without_a_model_id_is_rejected(string? modelId)
    {
        ShouldFailWith(LlmSettings.Valid().With("Llm:Models:Fast:ModelId", modelId), "Llm:Models:Fast:ModelId is required");
    }

    [Fact]
    public void A_default_route_naming_an_unknown_profile_is_rejected_with_the_known_profiles()
    {
        ShouldFailWith(
            LlmSettings.Valid().With("Llm:Default:Model", "Missing"),
            "Llm:Default:Model names 'Missing', which is not in Llm:Models (known: Fast, Reasoning).");
    }

    [Fact]
    public void A_default_route_without_a_profile_is_rejected()
    {
        ShouldFailWith(LlmSettings.Valid().Without("Llm:Default:Model"), "Llm:Default:Model is required");
    }

    [Fact]
    public void An_agent_route_naming_an_unknown_profile_is_rejected()
    {
        ShouldFailWith(
            LlmSettings.Valid().With("Llm:Agents:RequirementsAnalyst:Model", "Missing"),
            "Llm:Agents:RequirementsAnalyst:Model names 'Missing'");
    }

    [Fact]
    public void A_fallback_naming_an_unknown_profile_is_rejected_with_its_position()
    {
        ShouldFailWith(
            LlmSettings.Valid().With("Llm:Default:Fallbacks:0", "Missing"),
            "Llm:Default:Fallbacks:0 names 'Missing', which is not in Llm:Models");
    }

    [Fact]
    public void An_unknown_agent_name_is_rejected_with_the_known_agents()
    {
        ShouldFailWith(
            LlmSettings.Valid().With("Llm:Agents:Archtect:Model", "Fast"),
            "Llm:Agents:Archtect is not a known agent (known: IntakeChecker, RequirementsAnalyst, ");
    }

    [Fact]
    public void An_agent_that_requires_tool_calling_needs_a_tool_calling_profile_in_its_chain()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Models:Reasoning:ToolCalling", "false")
            .With("Llm:Agents:SolutionArchitect:Model", "Reasoning");

        ShouldFailWith(settings, "Llm:Agents:SolutionArchitect has no profile with ToolCalling: true in its chain");
    }

    [Fact]
    public void An_agent_that_requires_tool_calling_is_valid_when_a_fallback_supports_it()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Models:Reasoning:ToolCalling", "false")
            .With("Llm:Agents:SolutionArchitect:Model", "Reasoning")
            .With("Llm:Agents:SolutionArchitect:Fallbacks:0", "Fast");

        Failures(settings).ShouldBeEmpty();
    }

    [Fact]
    public void Tool_calling_agents_without_a_route_use_the_default_chain_and_it_must_support_tool_calling()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Models:Fast:ToolCalling", "false")
            .With("Llm:Models:Reasoning:ToolCalling", "false");

        ShouldFailWith(settings, "Llm:Default has no profile with ToolCalling: true in its chain");
    }

    [Theory]
    [InlineData("-1", false)]
    [InlineData("0", true)]
    [InlineData("5", true)]
    [InlineData("6", false)]
    public void Retries_per_endpoint_are_accepted_from_zero_to_five(string retries, bool accepted)
    {
        AssertBoundary(LlmSettings.Valid().With("Llm:Resilience:MaxRetriesPerEndpoint", retries), accepted, "Llm:Resilience:MaxRetriesPerEndpoint");
    }

    [Theory]
    [InlineData("00:00:00", false)]
    [InlineData("-00:00:01", false)]
    [InlineData("00:00:01", true)]
    [InlineData("00:10:00", true)]
    [InlineData("00:10:01", false)]
    public void The_attempt_timeout_is_accepted_above_zero_up_to_ten_minutes(string timeout, bool accepted)
    {
        AssertBoundary(LlmSettings.Valid().With("Llm:Resilience:AttemptTimeout", timeout), accepted, "Llm:Resilience:AttemptTimeout");
    }

    [Theory]
    [InlineData("00:00:00", false)]
    [InlineData("00:00:01", true)]
    [InlineData("00:02:00", true)]
    [InlineData("00:02:01", false)]
    public void The_startup_probe_timeout_is_accepted_above_zero_up_to_two_minutes(string timeout, bool accepted)
    {
        AssertBoundary(LlmSettings.Valid().With("Llm:StartupProbe:Timeout", timeout), accepted, "Llm:StartupProbe:Timeout");
    }

    [Fact]
    public void The_resilience_and_probe_limits_apply_even_when_the_llm_is_not_configured()
    {
        LlmSettings settings = LlmSettings.NotConfigured()
            .With("Llm:Resilience:MaxRetriesPerEndpoint", "9")
            .With("Llm:StartupProbe:Timeout", "00:00:00");

        string[] failures = Failures(settings);

        failures.ShouldContain(failure => failure.Contains("Llm:Resilience:MaxRetriesPerEndpoint", StringComparison.Ordinal));
        failures.ShouldContain(failure => failure.Contains("Llm:StartupProbe:Timeout", StringComparison.Ordinal));
    }

    [Fact]
    public void No_failure_message_contains_an_api_key_value()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Default:Model", "Missing")
            .With("Llm:Endpoints:Primary:BaseUrl", "ftp://primary.example.test/")
            .With("Llm:Agents:Archtect:Model", "Fast");

        string[] failures = Failures(settings);

        failures.ShouldNotBeEmpty();
        failures.ShouldAllBe(failure =>
            !failure.Contains(LlmSettings.PrimaryKey, StringComparison.Ordinal)
            && !failure.Contains(LlmSettings.SecondaryKey, StringComparison.Ordinal));
    }

    [Fact]
    public void A_missing_key_message_never_contains_the_key_of_the_other_endpoint()
    {
        string[] failures = Failures(LlmSettings.Valid().Without("Llm:Endpoints:Primary:ApiKey"));

        failures.ShouldNotBeEmpty();
        failures.ShouldAllBe(failure => !failure.Contains(LlmSettings.SecondaryKey, StringComparison.Ordinal));
    }

    private static void AssertBoundary(LlmSettings settings, bool accepted, string settingPath)
    {
        if (accepted)
        {
            Failures(settings).ShouldBeEmpty();
        }
        else
        {
            ShouldFailWith(settings, settingPath);
        }
    }
}
