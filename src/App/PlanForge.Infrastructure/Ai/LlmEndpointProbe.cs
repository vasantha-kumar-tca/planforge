using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PlanForge.Application.Contracts.Models.Integrations;
using PlanForge.Infrastructure.Ai.Options;

namespace PlanForge.Infrastructure.Ai;

/// <summary>
/// The only code that calls a model without a user asking (plan D7): once per start, in the background, one tiny
/// chat completion per profile that a chain uses, all in parallel inside <c>Llm:StartupProbe:Timeout</c>.
/// It verifies base URL, key and model alias together. Any HTTP success counts as reachable; the content is not judged.
/// It never blocks startup and never throws out of <see cref="ExecuteAsync"/>.
/// </summary>
internal sealed class LlmEndpointProbe(
    IOptions<LlmOptions> options,
    LlmEndpointRegistry registry,
    LlmEndpointProbeResults results,
    TimeProvider timeProvider,
    ILogger<LlmEndpointProbe> logger) : BackgroundService
{
    private const int ProbeMaxOutputTokens = 16;
    private const string ProbeMessage = "Reply with one word.";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Hand control back to the host at once, so nothing before the first request can delay startup.
        await Task.Yield();

        LlmOptions llm = options.Value;
        if (!llm.IsConfigured)
        {
            LlmLog.NotConfigured(logger, LlmKeyHint.HowToSetAll(LlmUsage.UsedEndpoints(llm)));
            return;
        }

        try
        {
            using var deadline = new CancellationTokenSource(llm.StartupProbe.Timeout, timeProvider);
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, deadline.Token);

            await Task.WhenAll(LlmUsage.UsedProfiles(llm).Select(profile => ProbeAsync(profile, llm.Models[profile], linked.Token, stoppingToken)));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping; the results stay as they are.
            return;
        }

        results.Complete();
    }

    private async Task ProbeAsync(string profileName, LlmModelProfileOptions profile, CancellationToken probeToken, CancellationToken stoppingToken)
    {
        long started = timeProvider.GetTimestamp();
        LlmFailure? failure = null;

        try
        {
            IChatClient client = registry.CreateProbeClient(profileName);
            await client.GetResponseAsync(ProbeMessage, new ChatOptions { MaxOutputTokens = ProbeMaxOutputTokens }, probeToken);
        }
        catch (Exception error) when (IsEndpointFailure(error, stoppingToken, out failure))
        {
            // Recorded below: a profile that fails the probe is reported, never fatal.
        }

        Record(profileName, profile, failure, timeProvider.GetElapsedTime(started));
    }

    // The probe is a boundary: whatever one profile throws becomes its failure kind, except the host stopping.
    private static bool IsEndpointFailure(Exception error, CancellationToken stoppingToken, [NotNullWhen(true)] out LlmFailure? failure)
    {
        failure = LlmFailureClassifier.Classify(error, stoppingToken);
        return failure is not null;
    }

    private void Record(string profileName, LlmModelProfileOptions profile, LlmFailure? failure, TimeSpan duration)
    {
        string endpointName = profile.Endpoint ?? string.Empty;
        string model = profile.ModelId ?? string.Empty;
        DateTimeOffset checkedAt = timeProvider.GetUtcNow();

        if (failure is null)
        {
            results.Record(new LlmEndpointProbeResult(profileName, endpointName, model, LlmEndpointReachability.Reachable, null, null, checkedAt, duration));
            LlmLog.EndpointReachable(logger, profileName, endpointName, (long)duration.TotalMilliseconds);
            return;
        }

        results.Record(new LlmEndpointProbeResult(
            profileName, endpointName, model, LlmEndpointReachability.Unreachable, failure.Kind, failure.HttpStatusCode, checkedAt, duration));
        LlmLog.EndpointUnreachable(logger, profileName, endpointName, failure.Kind, failure.HttpStatusCode);
    }
}
