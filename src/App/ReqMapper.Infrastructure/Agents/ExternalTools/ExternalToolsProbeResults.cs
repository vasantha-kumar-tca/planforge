using Microsoft.Extensions.Options;
using ReqMapper.Application.Contracts.Models.Integrations;
using ReqMapper.Application.Contracts.Services.Integrations;

namespace ReqMapper.Infrastructure.Agents.ExternalTools;

/// <summary>
/// The cache of the startup probe (cache-aside): written once per server by <see cref="ExternalToolsStartupProbe"/>, read
/// by the status route. A read never calls a server. It holds names, the host name, failure kinds and times, never a key,
/// a full address or exception text.
/// </summary>
internal sealed class ExternalToolsProbeResults : IExternalToolsStatusReader
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, ExternalToolServerSnapshot> _servers;
    private ExternalToolsProbeState _state;

    public ExternalToolsProbeResults(IOptions<ExternalToolsOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _servers = options.Value.Servers.ToDictionary(server => server.Key, server => Pending(server.Key, server.Value), StringComparer.Ordinal);
        _state = _servers.Count == 0 ? ExternalToolsProbeState.NotConfigured : ExternalToolsProbeState.Pending;
    }

    public ExternalToolsSnapshot Read()
    {
        lock (_lock)
        {
            return new ExternalToolsSnapshot(_state, [.. _servers.Values]);
        }
    }

    /// <summary>Marks the probe as running.</summary>
    public void Start() => SetState(ExternalToolsProbeState.Running);

    /// <summary>Marks the probe as finished.</summary>
    public void Complete() => SetState(ExternalToolsProbeState.Completed);

    /// <summary>Stores the outcome of one server.</summary>
    public void Record(string serverName, ExternalToolServerStatus status, ExternalToolFailureKind? failureKind, DateTimeOffset checkedAt, IReadOnlyList<string> missingTools)
    {
        ArgumentNullException.ThrowIfNull(missingTools);

        lock (_lock)
        {
            if (_servers.TryGetValue(serverName, out ExternalToolServerSnapshot? known))
            {
                _servers[serverName] = known with { Status = status, FailureKind = failureKind, CheckedAt = checkedAt, MissingTools = missingTools };
            }
        }
    }

    private void SetState(ExternalToolsProbeState state)
    {
        lock (_lock)
        {
            if (_state != ExternalToolsProbeState.NotConfigured)
            {
                _state = state;
            }
        }
    }

    private static ExternalToolServerSnapshot Pending(string name, ExternalToolServerOptions server) => new(
        name,
        HostOf(server.Url),
        ExternalToolServerStatus.Pending,
        null,
        null,
        server.Agents.ToDictionary(grant => grant.Key, grant => (IReadOnlyList<string>)[.. grant.Value], StringComparer.Ordinal),
        []);

    // Only the host name leaves this class: the address may carry a path, a query or credentials.
    private static string HostOf(string? url) => Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ? uri.Host : string.Empty;
}
