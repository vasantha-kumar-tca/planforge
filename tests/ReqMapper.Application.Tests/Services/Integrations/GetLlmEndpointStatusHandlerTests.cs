using ReqMapper.Application.Contracts.Models.Integrations;
using ReqMapper.Application.Contracts.Services.Integrations;
using ReqMapper.Application.Models.Integrations;
using ReqMapper.Application.Services.Integrations;

namespace ReqMapper.Application.Tests.Services.Integrations;

public sealed class GetLlmEndpointStatusHandlerTests
{
    private readonly ILlmEndpointStatusReader _reader = Substitute.For<ILlmEndpointStatusReader>();

    private LlmEndpointStatusResponse Handle(LlmProbeState state, params LlmEndpointProbeResult[] endpoints)
    {
        _reader.Read().Returns(new LlmProbeSnapshot(state, endpoints));
        return new GetLlmEndpointStatusHandler(_reader).Handle();
    }

    private static LlmEndpointProbeResult Failed(
        LlmProbeFailureKind kind, int? httpStatus = null, TimeSpan? duration = null, string profile = "Fast", string endpoint = "Gemini") =>
        new(profile, endpoint, "model-x", LlmEndpointReachability.Unreachable, kind, httpStatus, DateTimeOffset.UnixEpoch, duration);

    [Fact]
    public void Not_configured_gives_the_state_and_an_empty_list()
    {
        LlmEndpointStatusResponse response = Handle(LlmProbeState.NotConfigured);

        response.Probe.ShouldBe(LlmProbeState.NotConfigured);
        response.Endpoints.ShouldBeEmpty();
    }

    [Fact]
    public void A_reachable_endpoint_is_reported_with_its_timing()
    {
        var checkedAt = new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);
        var result = new LlmEndpointProbeResult(
            "Fast", "Gemini", "gemini-flash", LlmEndpointReachability.Reachable, null, null, checkedAt, TimeSpan.FromMilliseconds(420));

        LlmEndpointStatusItem item = Handle(LlmProbeState.Completed, result).Endpoints.Single();

        item.Profile.ShouldBe("Fast");
        item.Endpoint.ShouldBe("Gemini");
        item.Model.ShouldBe("gemini-flash");
        item.Status.ShouldBe(LlmEndpointReachability.Reachable);
        item.Reason.ShouldBe("Reachable.");
        item.CheckedAt.ShouldBe(checkedAt);
        item.DurationMilliseconds.ShouldBe(420);
    }

    [Fact]
    public void A_pending_endpoint_has_no_reason()
    {
        var pending = new LlmEndpointProbeResult("Fast", "Gemini", "m", LlmEndpointReachability.Pending, null, null, null, null);

        LlmEndpointStatusItem item = Handle(LlmProbeState.Running, pending).Endpoints.Single();

        item.Status.ShouldBe(LlmEndpointReachability.Pending);
        item.Reason.ShouldBeNull();
        item.DurationMilliseconds.ShouldBeNull();
    }

    [Fact]
    public void A_timeout_names_the_seconds_waited()
    {
        LlmEndpointStatusItem item = Handle(
            LlmProbeState.Completed, Failed(LlmProbeFailureKind.Timeout, duration: TimeSpan.FromSeconds(15))).Endpoints.Single();

        item.Reason.ShouldBe("Timed out after 15 s.");
    }

    [Fact]
    public void A_failed_connection_points_at_dns_or_network()
    {
        LlmEndpointStatusItem item = Handle(LlmProbeState.Completed, Failed(LlmProbeFailureKind.ConnectionFailed)).Endpoints.Single();

        item.Reason.ShouldBe("Could not connect (DNS or network).");
    }

    [Fact]
    public void A_rejected_key_names_the_endpoint_key_to_check()
    {
        LlmEndpointStatusItem item = Handle(
            LlmProbeState.Completed, Failed(LlmProbeFailureKind.Unauthorized, httpStatus: 401)).Endpoints.Single();

        item.Reason.ShouldBe("The endpoint rejected the API key (HTTP 401). Check Llm:Endpoints:Gemini:ApiKey.");
        item.HttpStatusCode.ShouldBe(401);
    }

    [Fact]
    public void Another_http_error_points_at_the_endpoint_base_url_and_the_profile_model_id()
    {
        LlmEndpointStatusItem item = Handle(
            LlmProbeState.Completed, Failed(LlmProbeFailureKind.HttpError, httpStatus: 404)).Endpoints.Single();

        item.Reason.ShouldBe("The endpoint answered HTTP 404; check Llm:Endpoints:Gemini:BaseUrl and Llm:Models:Fast:ModelId.");
    }

    [Fact]
    public void An_unexpected_failure_points_at_the_log()
    {
        LlmEndpointStatusItem item = Handle(LlmProbeState.Completed, Failed(LlmProbeFailureKind.Unexpected)).Endpoints.Single();

        item.Reason.ShouldBe("Unexpected error; see the log.");
    }

    [Fact]
    public void Items_are_ordered_by_profile_name_ignoring_case()
    {
        LlmEndpointStatusResponse response = Handle(
            LlmProbeState.Completed,
            Failed(LlmProbeFailureKind.Timeout, profile: "reasoning"),
            Failed(LlmProbeFailureKind.Timeout, profile: "Fast"),
            Failed(LlmProbeFailureKind.Timeout, profile: "Analyst"));

        response.Endpoints.Select(item => item.Profile).ShouldBe(["Analyst", "Fast", "reasoning"]);
    }
}
