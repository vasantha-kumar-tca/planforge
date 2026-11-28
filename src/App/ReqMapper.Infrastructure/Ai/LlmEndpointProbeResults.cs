using Microsoft.Extensions.Options;
using ReqMapper.Application.Integrations;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// The cache of the startup probe (cache-aside): written once per endpoint by <see cref="LlmEndpointProbe"/>, read
/// by the status route and the health check. A read never calls an endpoint. It holds names, failure kinds, status
/// codes and timings, never a key, URL or response body.
/// </summary>
internal sealed class LlmEndpointProbeResults : ILlmEndpointStatusReader
{
    private readonly Lock _lock = new();
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Dictionary<string, LlmEndpointProbeResult> _results;
    private LlmProbeState _state;

    public LlmEndpointProbeResults(IOptions<LlmOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        LlmOptions llm = options.Value;
        _results = llm.Endpoints.ToDictionary(
            endpoint => endpoint.Key,
            endpoint => Pending(endpoint.Key, endpoint.Value),
            StringComparer.OrdinalIgnoreCase);

        if (llm.IsConfigured)
        {
            _state = LlmProbeState.Running;
        }
        else
        {
            _state = LlmProbeState.NotConfigured;
            _completion.SetResult();
        }
    }

    /// <summary>Completes when the probe has finished (immediately when the LLM is not configured).</summary>
    public Task Completion => _completion.Task;

    public LlmProbeSnapshot Read()
    {
        lock (_lock)
        {
            return new LlmProbeSnapshot(_state, [.. _results.Values]);
        }
    }

    /// <summary>Stores the outcome of one endpoint.</summary>
    public void Record(LlmEndpointProbeResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        lock (_lock)
        {
            _results[result.EndpointName] = result;
        }
    }

    /// <summary>Marks the probe as finished.</summary>
    public void Complete()
    {
        lock (_lock)
        {
            _state = LlmProbeState.Completed;
        }

        _completion.TrySetResult();
    }

    private static LlmEndpointProbeResult Pending(string name, LlmEndpointOptions endpoint) =>
        new(name, endpoint.Model ?? string.Empty, LlmEndpointReachability.Pending, null, null, null, null);
}
