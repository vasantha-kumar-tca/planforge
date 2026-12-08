using ReqMapper.Application.Contracts.Models.Integrations;

namespace ReqMapper.Application.Models.Integrations;

/// <summary>The probe state and the configured external tool servers, ordered by name. <c>NotConfigured</c> comes with no servers.</summary>
public sealed record ExternalToolsStatusResponse(ExternalToolsProbeState Probe, IReadOnlyList<ExternalToolServerStatusItem> Servers);

/// <summary>
/// One external tool server. <paramref name="IsOn"/> is true when at least one agent is granted a tool from it.
/// <paramref name="Reason"/> is fixed copy for the failure kind, never exception text. <paramref name="Host"/> is the host name only.
/// </summary>
public sealed record ExternalToolServerStatusItem(
    string Name,
    string DisplayName,
    string Host,
    bool IsOn,
    ExternalToolServerStatus Status,
    string? Reason,
    DateTimeOffset? CheckedAt,
    IReadOnlyList<AgentToolGrantItem> Agents,
    IReadOnlyList<string> MissingTools);

/// <summary>The tools one agent may call on a server.</summary>
public sealed record AgentToolGrantItem(string AgentName, string AgentDisplayName, IReadOnlyList<string> Tools);
