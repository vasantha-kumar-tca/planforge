namespace ReqMapper.Agents.ExternalTools;

/// <summary>How one external tool call ended.</summary>
internal enum ExternalCallOutcome
{
    /// <summary>The tool answered.</summary>
    Succeeded,

    /// <summary>The guard refused the call, so the server was not called.</summary>
    Rejected,

    /// <summary>The call timed out, the transport broke or the server answered with an error.</summary>
    Failed,
}
