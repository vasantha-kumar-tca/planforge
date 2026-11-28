namespace ReqMapper.Application.Integrations;

/// <summary>Whether an endpoint answered the probe.</summary>
public enum LlmEndpointReachability
{
    Pending,
    Reachable,
    Unreachable,
}
