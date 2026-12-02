using Microsoft.Extensions.Options;
using ReqMapper.Application.Contracts.Models.Integrations;
using ReqMapper.Application.Contracts.Services.Integrations;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// The cache of the startup probe (cache-aside): written once per used profile by <see cref="LlmEndpointProbe"/>, read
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
        if (llm.IsConfigured)
        {
            _results = LlmUsage.UsedProfiles(llm).ToDictionary(
                profile => profile,
                profile => Pending(profile, llm.Models[profile]),
                StringComparer.OrdinalIgnoreCase);
            _state = LlmProbeState.Running;
        }
        else
        {
            _results = new Dictionary<string, LlmEndpointProbeResult>(StringComparer.OrdinalIgnoreCase);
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

    /// <summary>Stores the outcome of one profile.</summary>
    public void Record(LlmEndpointProbeResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        lock (_lock)
        {
            _results[result.ProfileName] = result;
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

    private static LlmEndpointProbeResult Pending(string profileName, LlmModelProfileOptions profile) =>
        new(profileName, profile.Endpoint ?? string.Empty, profile.ModelId ?? string.Empty, LlmEndpointReachability.Pending, null, null, null, null);
}
