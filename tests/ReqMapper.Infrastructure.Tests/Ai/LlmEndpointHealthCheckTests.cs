using Microsoft.Extensions.Diagnostics.HealthChecks;
using ReqMapper.Application.Integrations;
using ReqMapper.Infrastructure.Ai;

namespace ReqMapper.Infrastructure.Tests.Ai;

public sealed class LlmEndpointHealthCheckTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static LlmEndpointProbeResult Reachable(string name) =>
        new(name, "model", LlmEndpointReachability.Reachable, null, null, DateTimeOffset.UnixEpoch, TimeSpan.FromMilliseconds(100));

    private static LlmEndpointProbeResult Unreachable(string name) =>
        new(name, "model", LlmEndpointReachability.Unreachable, LlmProbeFailureKind.Timeout, null, DateTimeOffset.UnixEpoch, TimeSpan.FromSeconds(15));

    private static async Task<HealthCheckResult> CheckAsync(LlmSettings settings, params LlmEndpointProbeResult[] probed)
    {
        var results = new LlmEndpointProbeResults(LlmTestKit.OptionsOf(settings));
        foreach (LlmEndpointProbeResult result in probed)
        {
            results.Record(result);
        }

        if (probed.Length > 0)
        {
            results.Complete();
        }

        var check = new LlmEndpointHealthCheck(results, LlmTestKit.OptionsOf(settings));

        return await check.CheckHealthAsync(new HealthCheckContext(), Cancellation);
    }

    [Fact]
    public async Task Not_configured_is_healthy()
    {
        HealthCheckResult result = await CheckAsync(LlmSettings.NotConfigured());

        result.Status.ShouldBe(HealthStatus.Healthy);
    }

    [Fact]
    public async Task Every_endpoint_reachable_is_healthy_and_reported_by_name()
    {
        HealthCheckResult result = await CheckAsync(LlmSettings.Valid(), Reachable("Primary"), Reachable("Secondary"));

        result.Status.ShouldBe(HealthStatus.Healthy);
        result.Data.Keys.ShouldBe(["Primary", "Secondary"], ignoreOrder: true);
    }

    [Fact]
    public async Task A_probe_that_has_not_finished_is_degraded_with_a_clear_description()
    {
        var results = new LlmEndpointProbeResults(LlmTestKit.OptionsOf(LlmSettings.Valid()));
        var check = new LlmEndpointHealthCheck(results, LlmTestKit.OptionsOf(LlmSettings.Valid()));

        HealthCheckResult result = await check.CheckHealthAsync(new HealthCheckContext(), Cancellation);

        result.Status.ShouldBe(HealthStatus.Degraded);
        result.Description.ShouldBe("The startup probe has not finished.");
    }

    [Fact]
    public async Task A_failing_fallback_endpoint_is_degraded_because_the_default_chain_still_has_a_reachable_entry()
    {
        HealthCheckResult result = await CheckAsync(LlmSettings.Valid(), Reachable("Primary"), Unreachable("Secondary"));

        result.Status.ShouldBe(HealthStatus.Degraded);
        result.Data["Secondary"].ShouldBe("Unreachable (Timeout)");
    }

    [Fact]
    public async Task A_failing_primary_endpoint_is_degraded_while_a_fallback_of_the_default_chain_is_reachable()
    {
        HealthCheckResult result = await CheckAsync(LlmSettings.Valid(), Unreachable("Primary"), Reachable("Secondary"));

        result.Status.ShouldBe(HealthStatus.Degraded);
    }

    [Fact]
    public async Task No_reachable_entry_in_the_default_chain_is_unhealthy()
    {
        HealthCheckResult result = await CheckAsync(LlmSettings.Valid(), Unreachable("Primary"), Unreachable("Secondary"));

        result.Status.ShouldBe(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task A_reachable_endpoint_outside_the_default_chain_does_not_make_the_chain_healthy()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Endpoints:Spare:BaseUrl", "https://spare.example.test/v1/")
            .With("Llm:Endpoints:Spare:ApiKey", "spare-key")
            .With("Llm:Endpoints:Spare:Model", "spare-model");

        HealthCheckResult result = await CheckAsync(settings, Unreachable("Primary"), Unreachable("Secondary"), Reachable("Spare"));

        result.Status.ShouldBe(HealthStatus.Unhealthy);
    }
}
