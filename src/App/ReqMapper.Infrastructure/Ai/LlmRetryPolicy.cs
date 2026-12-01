using System.ClientModel.Primitives;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// The SDK's retry policy, unchanged except that it waits through an injected <see cref="TimeProvider"/> so tests
/// control the back-off. Which failures are retried, how often and how long the delay is stay the SDK's defaults.
/// </summary>
internal sealed class LlmRetryPolicy(int maxRetries, TimeProvider timeProvider) : ClientRetryPolicy(maxRetries)
{
    protected override async Task WaitAsync(TimeSpan time, CancellationToken cancellationToken) =>
        await Task.Delay(time, timeProvider, cancellationToken).ConfigureAwait(false);

    protected override void Wait(TimeSpan time, CancellationToken cancellationToken) =>
        WaitAsync(time, cancellationToken).GetAwaiter().GetResult();
}
