using PlanForge.Agents.Abstractions;

namespace PlanForge.Infrastructure.Tests.Agents.ExternalTools;

public sealed class ExternalToolsOptionsValidatorTests
{
    private static string Agent(string agentName) => $"{ExternalToolsSettings.ServerKey(ExternalToolsSettings.Server)}:Agents:{agentName}";

    [Fact]
    public void A_valid_server_passes()
    {
        ExternalToolsSettings.Valid().Validate().Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void No_servers_pass()
    {
        ExternalToolsSettings.Valid().Without("ExternalTools").Validate().Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Tools_granted_to_an_agent_that_does_not_accept_external_tools_fail()
    {
        var result = ExternalToolsSettings.Valid().With($"{Agent(AgentNames.RequirementsAnalyst)}:0", ExternalToolsSettings.SearchTool).Validate();

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldNotBeNull().ShouldContain("RequirementsAnalyst");
        result.FailureMessage.ShouldNotBeNull().ShouldContain("does not accept external tools");
    }

    [Fact]
    public void An_unknown_agent_name_fails()
    {
        var result = ExternalToolsSettings.Valid().With($"{Agent("NoSuchAgent")}:0", ExternalToolsSettings.SearchTool).Validate();

        result.FailureMessage.ShouldNotBeNull().ShouldContain("not a known agent name");
    }

    [Fact]
    public void An_agent_whose_chain_has_no_tool_calling_profile_fails()
    {
        var result = ExternalToolsSettings.Valid()
            .WithLlm(llm => llm.With("Llm:Models:Fast:ToolCalling", "false").With("Llm:Models:Reasoning:ToolCalling", "false"))
            .Validate();

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldNotBeNull().ShouldContain("GapRiskReviewer");
        result.FailureMessage.ShouldNotBeNull().ShouldContain("ToolCalling");
    }

    [Fact]
    public void A_fallback_with_tool_calling_is_enough()
    {
        ExternalToolsSettings.Valid()
            .WithLlm(llm => llm.With("Llm:Models:Fast:ToolCalling", "false"))
            .Validate().Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void An_agent_with_its_own_route_is_checked_against_that_route()
    {
        var result = ExternalToolsSettings.Valid()
            .WithLlm(llm => llm
                .With($"Llm:Agents:{AgentNames.GapRiskReviewer}:Model", "Plain")
                .With("Llm:Models:Plain:Endpoint", "Primary")
                .With("Llm:Models:Plain:ModelId", "plain-model")
                .With("Llm:Models:Plain:ToolCalling", "false"))
            .Validate();

        result.FailureMessage.ShouldNotBeNull().ShouldContain("GapRiskReviewer");
    }

    [Theory]
    [InlineData("ftp://docs.example.test/mcp")]
    [InlineData("stdio:npx")]
    [InlineData("docs.example.test/mcp")]
    [InlineData("")]
    public void A_url_that_is_not_an_absolute_http_address_fails(string url)
    {
        var result = ExternalToolsSettings.Valid().WithServer("Url", url).Validate();

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldNotBeNull().ShouldContain("absolute http or https");
    }

    [Theory]
    [InlineData("http://localhost:5000/mcp")]
    [InlineData("https://docs.example.test/mcp")]
    public void An_http_or_https_url_passes(string url)
    {
        ExternalToolsSettings.Valid().WithServer("Url", url).Validate().Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("https://docs.example.test")]
    [InlineData("docs.example.test/path")]
    [InlineData("docs.example.test:8443")]
    [InlineData("")]
    public void An_allowed_host_with_a_scheme_path_or_port_fails(string host)
    {
        var result = ExternalToolsSettings.Valid().WithServer("AllowedUrlHosts:0", host).Validate();

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldNotBeNull().ShouldContain("bare host name");
    }

    [Theory]
    [InlineData("bad name")]
    [InlineData("name.with.dots")]
    public void A_tool_name_outside_the_pattern_fails(string tool)
    {
        var result = ExternalToolsSettings.Valid().With($"{Agent(AgentNames.SolutionArchitect)}:0", tool).Validate();

        result.FailureMessage.ShouldNotBeNull().ShouldContain("tool name");
    }

    [Fact]
    public void A_server_name_outside_the_pattern_fails()
    {
        ExternalToolsSettings settings = ExternalToolsSettings.Valid().With($"{ExternalToolsSettings.ServerKey("bad name")}:Url", "https://docs.example.test/mcp");

        settings.Validate().FailureMessage.ShouldNotBeNull().ShouldContain("server name");
    }

    [Fact]
    public void An_api_key_header_without_a_key_fails()
    {
        var result = ExternalToolsSettings.Valid().WithServer("ApiKeyHeader", "X-Api-Key").Validate();

        result.FailureMessage.ShouldNotBeNull().ShouldContain("set together");
    }

    [Fact]
    public void A_key_without_a_header_fails_without_printing_the_key()
    {
        var result = ExternalToolsSettings.Valid().WithServer("ApiKey", "super-secret-value").Validate();

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldNotBeNull().ShouldNotContain("super-secret-value");
    }

    [Fact]
    public void A_header_and_key_together_pass()
    {
        ExternalToolsSettings.Valid().WithServer("ApiKeyHeader", "X-Api-Key").WithServer("ApiKey", "k").Validate().Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("00:02:01")]
    public void A_connect_timeout_outside_the_bounds_fails(string timeout)
    {
        ExternalToolsSettings.Valid().WithServer("ConnectTimeout", timeout).Validate().FailureMessage.ShouldNotBeNull().ShouldContain("ConnectTimeout");
    }

    [Theory]
    [InlineData("00:00:01")]
    [InlineData("00:02:00")]
    public void A_connect_timeout_at_the_bounds_passes(string timeout)
    {
        ExternalToolsSettings.Valid().WithServer("ConnectTimeout", timeout).Validate().Succeeded.ShouldBeTrue();
    }
}
