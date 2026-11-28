using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using ReqMapper.Application.Integrations;
using ReqMapper.Infrastructure.Ai;

namespace ReqMapper.Infrastructure.Tests.Ai;

public sealed class LlmEndpointProbeTests
{
    private static TimeSpan WaitLimit => TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
    private readonly CapturingLogger<LlmEndpointProbe> _logger = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private (LlmEndpointProbe Probe, LlmEndpointProbeResults Results) Build(LlmSettings settings, HttpMessageHandler network)
    {
        var results = new LlmEndpointProbeResults(LlmTestKit.OptionsOf(settings));
        var probe = new LlmEndpointProbe(
            LlmTestKit.OptionsOf(settings), LlmTestKit.Registry(settings, network), results, _time, _logger);

        return (probe, results);
    }

    private static async Task<LlmProbeSnapshot> RunToCompletionAsync(LlmEndpointProbe probe, LlmEndpointProbeResults results)
    {
        await probe.StartAsync(Cancellation);
        await results.Completion.WaitAsync(WaitLimit, Cancellation);
        await probe.StopAsync(Cancellation);

        return results.Read();
    }

    // The fake clock is shared by all probes: advance it only once the answering endpoint is stored,
    // or its own deadline would fire too.
    private static async Task SecondaryIsRecordedAsync(LlmEndpointProbeResults results)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(WaitLimit);

        while (Result(results.Read(), "Secondary").Reachability != LlmEndpointReachability.Reachable)
        {
            limit.Token.ThrowIfCancellationRequested();
            await Task.Yield();
        }
    }

    private static LlmEndpointProbeResult Result(LlmProbeSnapshot snapshot, string name) =>
        snapshot.Endpoints.Single(endpoint => endpoint.EndpointName == name);

    [Fact]
    public async Task Each_configured_endpoint_receives_exactly_one_minimal_request_even_when_several_routes_share_it()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Agents:TaskDecomposer:Endpoint", "Primary")
            .With("Llm:Agents:ResourceMatcher:Endpoint", "Primary");
        var network = new StubHttpHandler(_ => Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(settings, network);

        await RunToCompletionAsync(probe, results);

        network.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(1);
        network.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(1);
        network.Requests.ShouldAllBe(request => request.Body.Contains("\"max_completion_tokens\":16", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_reachable_endpoint_is_stored_by_name_with_its_model_and_timing()
    {
        var network = new StubHttpHandler(_ => Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.Valid(), network);

        LlmProbeSnapshot snapshot = await RunToCompletionAsync(probe, results);

        snapshot.State.ShouldBe(LlmProbeState.Completed);
        LlmEndpointProbeResult primary = Result(snapshot, "Primary");
        primary.Reachability.ShouldBe(LlmEndpointReachability.Reachable);
        primary.Model.ShouldBe("primary-model");
        primary.FailureKind.ShouldBeNull();
        primary.CheckedAt.ShouldBe(_time.GetUtcNow());
        primary.Duration.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, LlmProbeFailureKind.Unauthorized, 401)]
    [InlineData(HttpStatusCode.Forbidden, LlmProbeFailureKind.Unauthorized, 403)]
    [InlineData(HttpStatusCode.ServiceUnavailable, LlmProbeFailureKind.HttpError, 503)]
    [InlineData(HttpStatusCode.NotFound, LlmProbeFailureKind.HttpError, 404)]
    public async Task A_failing_status_is_stored_with_its_kind_and_code_while_the_other_endpoint_stays_reachable(
        HttpStatusCode status, LlmProbeFailureKind kind, int code)
    {
        var network = new StubHttpHandler(request => request.RequestUri?.Host == LlmTestKit.PrimaryHost ? Reply.Status(status) : Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.Valid(), network);

        LlmProbeSnapshot snapshot = await RunToCompletionAsync(probe, results);

        LlmEndpointProbeResult primary = Result(snapshot, "Primary");
        primary.Reachability.ShouldBe(LlmEndpointReachability.Unreachable);
        primary.FailureKind.ShouldBe(kind);
        primary.HttpStatusCode.ShouldBe(code);
        Result(snapshot, "Secondary").Reachability.ShouldBe(LlmEndpointReachability.Reachable);
        network.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(1, "The probe sends one request and never retries.");
    }

    [Fact]
    public async Task A_connection_failure_is_stored_as_connection_failed()
    {
        var network = new StubHttpHandler(request => request.RequestUri?.Host == LlmTestKit.PrimaryHost
            ? throw new HttpRequestException("no route to host")
            : Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.Valid(), network);

        LlmProbeSnapshot snapshot = await RunToCompletionAsync(probe, results);

        Result(snapshot, "Primary").FailureKind.ShouldBe(LlmProbeFailureKind.ConnectionFailed);
        Result(snapshot, "Primary").HttpStatusCode.ShouldBeNull();
    }

    [Fact]
    public async Task An_endpoint_that_does_not_answer_within_the_probe_timeout_is_stored_as_a_timeout_with_that_duration()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var network = new StubHttpHandler(async (request, token) =>
        {
            if (request.RequestUri?.Host != LlmTestKit.PrimaryHost)
            {
                return Reply.Chat("pong");
            }

            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return Reply.Chat("never");
        });
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.Valid(), network);

        await probe.StartAsync(Cancellation);
        await started.Task.WaitAsync(WaitLimit, Cancellation);
        await SecondaryIsRecordedAsync(results);
        _time.Advance(TimeSpan.FromSeconds(15));
        await results.Completion.WaitAsync(WaitLimit, Cancellation);
        await probe.StopAsync(Cancellation);

        LlmEndpointProbeResult primary = Result(results.Read(), "Primary");
        primary.Reachability.ShouldBe(LlmEndpointReachability.Unreachable);
        primary.FailureKind.ShouldBe(LlmProbeFailureKind.Timeout);
        primary.Duration.ShouldBe(TimeSpan.FromSeconds(15));
        Result(results.Read(), "Secondary").Reachability.ShouldBe(LlmEndpointReachability.Reachable);
    }

    [Fact]
    public async Task Host_start_completes_while_a_probe_is_still_blocked()
    {
        var network = new StubHttpHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return Reply.Chat("never");
        });
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.Valid(), network);

        await probe.StartAsync(Cancellation).WaitAsync(WaitLimit, Cancellation);

        results.Completion.IsCompleted.ShouldBeFalse();
        LlmProbeSnapshot running = results.Read();
        running.State.ShouldBe(LlmProbeState.Running);
        running.Endpoints.ShouldAllBe(endpoint => endpoint.Reachability == LlmEndpointReachability.Pending);

        await probe.StopAsync(Cancellation);
    }

    [Fact]
    public async Task Each_failing_endpoint_is_logged_once_by_name_and_kind_and_never_with_a_key_or_body()
    {
        var network = new StubHttpHandler(request => request.RequestUri?.Host == LlmTestKit.PrimaryHost
            ? Reply.Status(HttpStatusCode.Unauthorized)
            : Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.Valid(), network);

        LlmProbeSnapshot snapshot = await RunToCompletionAsync(probe, results);

        LogEntry warning = _logger.Entries.Single(entry => entry.Level == LogLevel.Warning);
        warning.Message.ShouldContain("Primary");
        warning.Message.ShouldContain("Unauthorized");
        warning.Message.ShouldContain("401");
        AssertNothingSecretIn(string.Join('\n', _logger.Entries.Select(entry => entry.Message)));
        AssertNothingSecretIn(JsonSerializer.Serialize(snapshot));
    }

    [Fact]
    public async Task When_the_llm_is_not_configured_the_probe_logs_one_warning_and_sends_nothing()
    {
        var network = new StubHttpHandler(_ => Reply.Chat("never"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.NotConfigured(), network);

        await probe.StartAsync(Cancellation);
        await probe.ExecuteTask!.WaitAsync(WaitLimit, Cancellation);
        await probe.StopAsync(Cancellation);

        network.Requests.ShouldBeEmpty();
        results.Read().State.ShouldBe(LlmProbeState.NotConfigured);
        results.Read().Endpoints.ShouldBeEmpty();
        results.Completion.IsCompletedSuccessfully.ShouldBeTrue();
        LogEntry warning = _logger.Entries.Single();
        warning.Level.ShouldBe(LogLevel.Warning);
        warning.Message.ShouldContain("Llm:Endpoints");
        warning.Message.ShouldContain("Llm:Default");
    }

    private static void AssertNothingSecretIn(string text)
    {
        text.ShouldNotContain(LlmSettings.PrimaryKey);
        text.ShouldNotContain(LlmSettings.SecondaryKey);
        text.ShouldNotContain("secret body");
        text.ShouldNotContain("example.test");
    }
}
