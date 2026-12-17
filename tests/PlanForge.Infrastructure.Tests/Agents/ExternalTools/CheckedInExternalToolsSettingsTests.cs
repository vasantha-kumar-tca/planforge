using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using PlanForge.Agents;
using PlanForge.Agents.Abstractions;
using PlanForge.Infrastructure.Agents.ExternalTools;
using PlanForge.Infrastructure.Ai.Options;

namespace PlanForge.Infrastructure.Tests.Agents.ExternalTools;

/// <summary>
/// ADR 0015: the limits ship in <c>appsettings.json</c> and Microsoft Learn ships in <c>appsettings.Development.json</c>
/// and <c>appsettings.Production.json</c>, so the base and the Testing environment call nothing external. These tests bind the real files, so a wrong agent name or tool grant fails here and not at first start.
/// </summary>
public sealed class CheckedInExternalToolsSettingsTests
{
    private static string CheckedInFile(string name) => Path.Combine(AppContext.BaseDirectory, "CheckedIn", name);

    private static IConfigurationRoot Base() =>
        new ConfigurationBuilder().AddJsonFile(CheckedInFile("appsettings.json"), optional: false).Build();

    private static IConfigurationBuilder BaseWith(string environment) =>
        new ConfigurationBuilder()
            .AddJsonFile(CheckedInFile("appsettings.json"), optional: false)
            .AddJsonFile(CheckedInFile($"appsettings.{environment}.json"), optional: false);

    private static ExternalToolsOptions ExternalTools(IConfiguration configuration) =>
        configuration.GetSection(ExternalToolsOptions.SectionName).Get<ExternalToolsOptions>() ?? new ExternalToolsOptions();

    [Fact]
    public void The_call_limits_are_the_ones_the_plan_names()
    {
        PlanForgeAgentsOptions options = Base().GetSection(PlanForgeAgentsOptions.SectionName).Get<PlanForgeAgentsOptions>()
            ?? new PlanForgeAgentsOptions();

        options.ExternalTools.CallTimeout.ShouldBe(TimeSpan.FromSeconds(20));
        options.ExternalTools.MaxCallsPerStep.ShouldBe(5);
        options.ExternalTools.MaxArgumentCharacters.ShouldBe(500);
        options.ExternalTools.MaxResultCharacters.ShouldBe(8000);
    }

    [Fact]
    public void The_base_settings_configure_no_server_so_the_base_and_test_environments_call_nothing_external()
    {
        Base().GetSection("ExternalTools:Servers").GetChildren().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void The_environment_configures_Microsoft_Learn_for_the_two_agents_that_accept_external_tools(string environment)
    {
        ExternalToolsOptions options = ExternalTools(BaseWith(environment).Build());

        ExternalToolServerOptions learn = options.Servers["MicrosoftLearn"];
        learn.Url.ShouldBe("https://learn.microsoft.com/api/mcp");
        learn.AllowedUrlHosts.ShouldBe(["learn.microsoft.com"]);
        learn.Agents.Keys.ShouldBe([AgentNames.SolutionArchitect, AgentNames.GapRiskReviewer], ignoreOrder: true);
        learn.Agents.Values.ShouldAllBe(tools => tools.Count == 2 && tools.Contains("microsoft_docs_search") && tools.Contains("microsoft_docs_fetch"));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void The_environment_configures_AWS_Knowledge_for_the_solution_architect_only(string environment)
    {
        ExternalToolsOptions options = ExternalTools(BaseWith(environment).Build());

        ExternalToolServerOptions aws = options.Servers["AwsKnowledge"];
        aws.Url.ShouldBe("https://knowledge-mcp.global.api.aws");
        aws.ConnectTimeout.ShouldBe(TimeSpan.FromSeconds(10));
        aws.AllowedUrlHosts.ShouldBe(["docs.aws.amazon.com", "aws.amazon.com"], ignoreOrder: true);
        aws.Agents.Keys.ShouldBe([AgentNames.SolutionArchitect]);
        aws.Agents[AgentNames.SolutionArchitect].ShouldBe(["aws___search_documentation", "aws___read_documentation"], ignoreOrder: true);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public void The_environment_settings_with_the_llm_key_pass_the_startup_validation(string environment)
    {
        IConfigurationRoot configuration = BaseWith(environment)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Llm:Endpoints:LiteLlm:ApiKey"] = "test-virtual-key-value" })
            .Build();
        LlmOptions llm = configuration.GetSection(LlmOptions.SectionName).Get<LlmOptions>() ?? new LlmOptions();

        var result = new ExternalToolsOptionsValidator(Options.Create(llm)).Validate(null, ExternalTools(configuration));

        result.Failed.ShouldBeFalse(result.FailureMessage);
    }
}
