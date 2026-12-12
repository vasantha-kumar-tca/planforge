using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.ExternalTools;
using ReqMapper.Infrastructure.Agents.ExternalTools;

namespace ReqMapper.Infrastructure.Tests.Agents.ExternalTools;

public sealed class McpExternalToolSourceTests
{
    private readonly FakeMcpServerCatalog _catalog = new();
    private int _closed;

    private McpExternalToolSource Source(ExternalToolsSettings? settings = null) =>
        new(_catalog, Options.Create((settings ?? ExternalToolsSettings.Valid()).Bind()), NullLogger<McpExternalToolSource>.Instance);

    private static AIFunction Tool(string name) => AIFunctionFactory.Create(() => "ok", name);

    private McpServerSession SessionOffering(params string[] toolNames) =>
        new(toolNames.Select(Tool).ToList(), () =>
        {
            _closed++;
            return ValueTask.CompletedTask;
        });

    [Fact]
    public async Task Only_the_tools_on_the_agents_allow_list_are_handed_over()
    {
        _catalog.Serving(ExternalToolsSettings.Server, SessionOffering(ExternalToolsSettings.SearchTool, "docs_delete_everything"));

        await using ExternalToolSet set = await Source().GetToolsAsync(AgentNames.SolutionArchitect, TestContext.Current.CancellationToken);

        ExternalTool tool = set.Tools.ShouldHaveSingleItem();
        tool.Function.Name.ShouldBe(ExternalToolsSettings.SearchTool);
        tool.SourceName.ShouldBe(ExternalToolsSettings.Server);
        tool.AllowedUrlHosts.ShouldBe([ExternalToolsSettings.AllowedHost]);
        set.UnavailableSources.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_tool_the_server_does_not_offer_is_left_out_and_the_step_goes_on()
    {
        _catalog.Serving(ExternalToolsSettings.Server, SessionOffering("something_else"));

        await using ExternalToolSet set = await Source().GetToolsAsync(AgentNames.SolutionArchitect, TestContext.Current.CancellationToken);

        set.Tools.ShouldBeEmpty();
        set.UnavailableSources.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_server_that_is_down_is_reported_as_unavailable()
    {
        _catalog.Serving(ExternalToolsSettings.Server, McpServerSession.Unavailable);

        await using ExternalToolSet set = await Source().GetToolsAsync(AgentNames.GapRiskReviewer, TestContext.Current.CancellationToken);

        set.Tools.ShouldBeEmpty();
        set.UnavailableSources.ShouldBe([ExternalToolsSettings.Server]);
    }

    [Fact]
    public async Task An_agent_without_a_grant_gets_an_empty_set_and_no_server_is_contacted()
    {
        await using ExternalToolSet set = await Source().GetToolsAsync(AgentNames.TaskDecomposer, TestContext.Current.CancellationToken);

        set.Tools.ShouldBeEmpty();
        set.UnavailableSources.ShouldBeEmpty();
        _catalog.Connected.ShouldBeEmpty();
    }

    [Fact]
    public async Task Disposing_the_set_closes_every_session_that_was_opened()
    {
        _catalog.Serving(ExternalToolsSettings.Server, SessionOffering(ExternalToolsSettings.SearchTool));
        ExternalToolSet set = await Source().GetToolsAsync(AgentNames.SolutionArchitect, TestContext.Current.CancellationToken);
        _closed.ShouldBe(0);

        await set.DisposeAsync();

        _closed.ShouldBe(1);
    }

    [Fact]
    public async Task A_session_that_fails_to_close_neither_throws_nor_keeps_the_others_open()
    {
        McpServerSession broken = new([Tool(ExternalToolsSettings.SearchTool)], () => throw new HttpRequestException("connection reset"));
        _catalog.Serving(ExternalToolsSettings.Server, broken).Serving("Second", SessionOffering(ExternalToolsSettings.SearchTool));
        ExternalToolSet set = await Source(WithSecondServer()).GetToolsAsync(AgentNames.SolutionArchitect, TestContext.Current.CancellationToken);

        await Should.NotThrowAsync(async () => await set.DisposeAsync());

        _catalog.Connected.ShouldBe([ExternalToolsSettings.Server, "Second"]);
        _closed.ShouldBe(1);
    }

    private static ExternalToolsSettings WithSecondServer() =>
        ExternalToolsSettings.Valid()
            .With($"{ExternalToolsSettings.ServerKey("Second")}:Url", "https://second.example.test/mcp")
            .With($"{ExternalToolsSettings.ServerKey("Second")}:Agents:{AgentNames.SolutionArchitect}:0", ExternalToolsSettings.SearchTool);

    [Fact]
    public async Task Cancelling_while_connecting_closes_the_sessions_already_opened()
    {
        _catalog.Serving(ExternalToolsSettings.Server, SessionOffering(ExternalToolsSettings.SearchTool)).Cancelling("Second");

        await Should.ThrowAsync<OperationCanceledException>(
            () => Source(WithSecondServer()).GetToolsAsync(AgentNames.SolutionArchitect, TestContext.Current.CancellationToken));

        _closed.ShouldBe(1);
    }
}
