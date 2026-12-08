namespace ReqMapper.Agents.Abstractions.ExternalTools;

/// <summary>
/// The port through which a host gives an agent tools that live outside the process, for example tools of an MCP server.
/// </summary>
/// <remarks>
/// The library asks only for agents whose <see cref="AgentDescriptor.AcceptsExternalTools"/> is set. It asks once per agent
/// step and disposes the returned set when the step ends, so a host may open one session per step. Without a host
/// registration the library uses a source that has no tools.
/// </remarks>
public interface IExternalToolSource
{
    /// <summary>Gets the external tools the host grants to an agent for one agent step.</summary>
    /// <param name="agentName">The agent's name, one of the <see cref="AgentNames"/> constants.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The tools, and the names of the sources that were configured but could not be reached. Never <see langword="null"/>.</returns>
    Task<ExternalToolSet> GetToolsAsync(string agentName, CancellationToken cancellationToken);
}
