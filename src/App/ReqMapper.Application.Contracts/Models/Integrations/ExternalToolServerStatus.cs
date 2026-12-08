namespace ReqMapper.Application.Contracts.Models.Integrations;

/// <summary>What the startup probe found out about one external tool server.</summary>
public enum ExternalToolServerStatus
{
    Pending,
    Reachable,
    Unreachable,
}
