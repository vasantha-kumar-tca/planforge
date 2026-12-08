using ReqMapper.Application.Contracts.Models.Integrations;
using ReqMapper.Application.Contracts.Services.Integrations;
using ReqMapper.Application.Models.Integrations;
using ReqMapper.Application.Services.Integrations;

namespace ReqMapper.Application.Tests.Services.Integrations;

public sealed class GetExternalToolsStatusHandlerTests
{
    private static readonly DateTimeOffset _checkedAt = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private readonly IExternalToolsStatusReader _reader = Substitute.For<IExternalToolsStatusReader>();

    private ExternalToolsStatusResponse Handle(ExternalToolsProbeState state, params ExternalToolServerSnapshot[] servers)
    {
        _reader.Read().Returns(new ExternalToolsSnapshot(state, servers));

        return new GetExternalToolsStatusHandler(_reader).Handle();
    }

    private static ExternalToolServerSnapshot Server(
        string name = "MicrosoftLearn",
        ExternalToolServerStatus status = ExternalToolServerStatus.Reachable,
        ExternalToolFailureKind? failure = null,
        Dictionary<string, IReadOnlyList<string>>? grants = null,
        string[]? missing = null) =>
        new(name, "learn.microsoft.com", status, failure, _checkedAt, grants ?? [], missing ?? []);

    [Fact]
    public void Not_configured_gives_the_state_and_no_servers()
    {
        ExternalToolsStatusResponse response = Handle(ExternalToolsProbeState.NotConfigured);

        response.Probe.ShouldBe(ExternalToolsProbeState.NotConfigured);
        response.Servers.ShouldBeEmpty();
    }

    [Fact]
    public void A_server_with_granted_tools_is_on_and_lists_each_agent_by_name()
    {
        ExternalToolServerStatusItem item = Handle(
            ExternalToolsProbeState.Completed,
            Server(
                grants: new()
                {
                    ["SolutionArchitect"] = ["microsoft_docs_search"],
                    ["GapRiskReviewer"] = ["microsoft_docs_search", "microsoft_docs_fetch"],
                },
                missing: ["microsoft_code_sample_search"])).Servers.Single();

        item.DisplayName.ShouldBe("Microsoft Learn");
        item.Host.ShouldBe("learn.microsoft.com");
        item.IsOn.ShouldBeTrue();
        item.Status.ShouldBe(ExternalToolServerStatus.Reachable);
        item.Reason.ShouldBeNull();
        item.CheckedAt.ShouldBe(_checkedAt);
        item.Agents.Select(agent => agent.AgentDisplayName).ShouldBe(["Gap & Risk Reviewer", "Solution Architect"]);
        item.Agents[0].Tools.ShouldBe(["microsoft_docs_search", "microsoft_docs_fetch"]);
        item.MissingTools.ShouldBe(["microsoft_code_sample_search"]);
    }

    [Fact]
    public void A_server_no_agent_may_use_is_off()
    {
        Handle(ExternalToolsProbeState.Completed, Server(grants: new() { ["SolutionArchitect"] = [] })).Servers.Single().IsOn.ShouldBeFalse();
    }

    [Theory]
    [InlineData(ExternalToolFailureKind.Timeout, "Did not answer in time.")]
    [InlineData(ExternalToolFailureKind.Refused, "The connection was refused.")]
    [InlineData(ExternalToolFailureKind.HttpError, "The server answered with an HTTP error.")]
    [InlineData(ExternalToolFailureKind.Other, "Unexpected error; see the log.")]
    public void An_unreachable_server_gets_fixed_copy_for_its_failure_kind(ExternalToolFailureKind kind, string reason)
    {
        Handle(ExternalToolsProbeState.Completed, Server(status: ExternalToolServerStatus.Unreachable, failure: kind)).Servers.Single().Reason.ShouldBe(reason);
    }

    [Fact]
    public void A_pending_server_has_no_reason_and_servers_are_ordered_by_name()
    {
        ExternalToolsStatusResponse response = Handle(
            ExternalToolsProbeState.Running,
            Server(name: "Zeta", status: ExternalToolServerStatus.Pending),
            Server(name: "Alpha", status: ExternalToolServerStatus.Pending));

        response.Servers.Select(server => server.Name).ShouldBe(["Alpha", "Zeta"]);
        response.Servers.ShouldAllBe(server => server.Reason == null);
    }
}
