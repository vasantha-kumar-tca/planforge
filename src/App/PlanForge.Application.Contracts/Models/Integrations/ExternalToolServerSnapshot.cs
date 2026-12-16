namespace PlanForge.Application.Contracts.Models.Integrations;

/// <summary>
/// One configured external tool server. <paramref name="Host"/> is the host name only, never the full address or a key.
/// <paramref name="AgentTools"/> maps an agent name to the tools it is granted; <paramref name="MissingTools"/> lists
/// granted tools the server does not offer.
/// </summary>
public sealed record ExternalToolServerSnapshot(
    string Name,
    string Host,
    ExternalToolServerStatus Status,
    ExternalToolFailureKind? FailureKind,
    DateTimeOffset? CheckedAt,
    IReadOnlyDictionary<string, IReadOnlyList<string>> AgentTools,
    IReadOnlyList<string> MissingTools);
