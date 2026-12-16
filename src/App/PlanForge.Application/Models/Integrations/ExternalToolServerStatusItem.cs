using PlanForge.Application.Contracts.Models.Integrations;

namespace PlanForge.Application.Models.Integrations;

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
