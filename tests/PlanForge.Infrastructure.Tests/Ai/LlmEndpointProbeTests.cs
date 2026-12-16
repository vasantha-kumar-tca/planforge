using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using PlanForge.Application.Contracts.Models.Integrations;
using PlanForge.Infrastructure.Ai;

namespace PlanForge.Infrastructure.Tests.Ai;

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
    private static async Task ReasoningIsRecordedAsync(LlmEndpointProbeResults results)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(WaitLimit);

        while (Result(results.Read(), "Reasoning").Reachability != LlmEndpointReachability.Reachable)
        {
            limit.Token.ThrowIfCancellationRequested();
            await Task.Yield();
        }
    }

    private static LlmEndpointProbeResult Result(LlmProbeSnapshot snapshot, string profileName) =>
        snapshot.Endpoints.Single(endpoint => endpoint.ProfileName == profileName);

    [Fact]
    public async Task Each_used_profile_receives_exactly_one_minimal_request_even_when_several_routes_share_it()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Agents:TaskDecomposer:Model", "Fast")
            .With("Llm:Agents:ResourceMatcher:Model", "Fast");
        var network = new StubHttpHandler(_ => Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(settings, network);

        await RunToCompletionAsync(probe, results);

        network.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(1);
        network.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(1);
        network.Requests.ShouldAllBe(request => request.Body.Contains("\"max_completion_tokens\":16", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_reachable_profile_is_stored_by_name_with_its_endpoint_model_id_and_timing()
    {
        var network = new StubHttpHandler(_ => Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.Valid(), network);

        LlmProbeSnapshot snapshot = await RunToCompletionAsync(probe, results);

        snapshot.State.ShouldBe(LlmProbeState.Completed);
        LlmEndpointProbeResult primary = Result(snapshot, "Fast");
        primary.Reachability.ShouldBe(LlmEndpointReachability.Reachable);
        primary.EndpointName.ShouldBe("Primary");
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
    public async Task A_failing_status_is_stored_with_its_kind_and_code_while_the_other_profile_stays_reachable(
        HttpStatusCode status, LlmProbeFailureKind kind, int code)
    {
        var network = new StubHttpHandler(request => request.RequestUri?.Host == LlmTestKit.PrimaryHost ? Reply.Status(status) : Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.Valid(), network);

        LlmProbeSnapshot snapshot = await RunToCompletionAsync(probe, results);

        LlmEndpointProbeResult primary = Result(snapshot, "Fast");
        primary.Reachability.ShouldBe(LlmEndpointReachability.Unreachable);
        primary.FailureKind.ShouldBe(kind);
        primary.HttpStatusCode.ShouldBe(code);
        Result(snapshot, "Reasoning").Reachability.ShouldBe(LlmEndpointReachability.Reachable);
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

        Result(snapshot, "Fast").FailureKind.ShouldBe(LlmProbeFailureKind.ConnectionFailed);
        Result(snapshot, "Fast").HttpStatusCode.ShouldBeNull();
    }

    [Fact]
    public async Task A_profile_that_does_not_answer_within_the_probe_timeout_is_stored_as_a_timeout_with_that_duration()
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
        await ReasoningIsRecordedAsync(results);
        _time.Advance(TimeSpan.FromSeconds(15));
        await results.Completion.WaitAsync(WaitLimit, Cancellation);
        await probe.StopAsync(Cancellation);

        LlmEndpointProbeResult primary = Result(results.Read(), "Fast");
        primary.Reachability.ShouldBe(LlmEndpointReachability.Unreachable);
        primary.FailureKind.ShouldBe(LlmProbeFailureKind.Timeout);
        primary.Duration.ShouldBe(TimeSpan.FromSeconds(15));
        Result(results.Read(), "Reasoning").Reachability.ShouldBe(LlmEndpointReachability.Reachable);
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
    public async Task Each_failing_profile_is_logged_once_by_name_and_kind_and_never_with_a_key_or_body()
    {
        var network = new StubHttpHandler(request => request.RequestUri?.Host == LlmTestKit.PrimaryHost
            ? Reply.Status(HttpStatusCode.Unauthorized)
            : Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(LlmSettings.Valid(), network);

        LlmProbeSnapshot snapshot = await RunToCompletionAsync(probe, results);

        LogEntry warning = _logger.Entries.Single(entry => entry.Level == LogLevel.Warning);
        warning.Message.ShouldContain("Fast");
        warning.Message.ShouldContain("Primary");
        warning.Message.ShouldContain("Unauthorized");
        warning.Message.ShouldContain("401");
        AssertNothingSecretIn(string.Join('\n', _logger.Entries.Select(entry => entry.Message)));
        AssertNothingSecretIn(JsonSerializer.Serialize(snapshot));
    }

    [Fact]
    public async Task A_profile_no_chain_uses_is_neither_probed_nor_reported()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Endpoints:Spare:BaseUrl", "https://spare.example.test/v1/")
            .With("Llm:Models:Spare:Endpoint", "Spare")
            .With("Llm:Models:Spare:ModelId", "spare-model");
        var network = new StubHttpHandler(_ => Reply.Chat("pong"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(settings, network);

        LlmProbeSnapshot snapshot = await RunToCompletionAsync(probe, results);

        snapshot.Endpoints.Select(result => result.ProfileName).ShouldBe(["Fast", "Reasoning"], ignoreOrder: true);
        network.Requests.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Without_any_shape_the_probe_logs_one_warning_and_sends_nothing()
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
        warning.Message.ShouldContain("ApiKey");
    }

    [Fact]
    public async Task Without_a_key_the_probe_sends_nothing_and_warns_once_naming_each_key_and_the_command()
    {
        LlmSettings settings = LlmSettings.Valid().Without("Llm:Endpoints:Primary:ApiKey").Without("Llm:Endpoints:Secondary:ApiKey");
        var network = new StubHttpHandler(_ => Reply.Chat("never"));
        (LlmEndpointProbe probe, LlmEndpointProbeResults results) = Build(settings, network);

        await probe.StartAsync(Cancellation);
        await probe.ExecuteTask!.WaitAsync(WaitLimit, Cancellation);
        await probe.StopAsync(Cancellation);

        network.Requests.ShouldBeEmpty();
        results.Read().State.ShouldBe(LlmProbeState.NotConfigured);
        LogEntry warning = _logger.Entries.Single();
        warning.Level.ShouldBe(LogLevel.Warning);
        warning.Message.ShouldContain("Llm:Endpoints:Primary:ApiKey");
        warning.Message.ShouldContain("Llm:Endpoints:Secondary:ApiKey");
        warning.Message.ShouldContain("dotnet user-secrets set");
    }

    private static void AssertNothingSecretIn(string text)
    {
        text.ShouldNotContain(LlmSettings.PrimaryKey);
        text.ShouldNotContain(LlmSettings.SecondaryKey);
        text.ShouldNotContain("secret body");
        text.ShouldNotContain("example.test");
    }
}
