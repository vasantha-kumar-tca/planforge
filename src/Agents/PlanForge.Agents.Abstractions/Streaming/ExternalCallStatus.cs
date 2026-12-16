namespace PlanForge.Agents.Abstractions.Streaming;

/// <summary>Where an external tool call is.</summary>
public enum ExternalCallStatus
{
    /// <summary>The call passed the checks and is waiting for the server.</summary>
    Running,

    /// <summary>The server answered.</summary>
    Done,

    /// <summary>The guard refused the call; the server was not called.</summary>
    Refused,

    /// <summary>The transport broke or the server answered with an error.</summary>
    Failed,

    /// <summary>The server did not answer in time.</summary>
    TimedOut,
}
