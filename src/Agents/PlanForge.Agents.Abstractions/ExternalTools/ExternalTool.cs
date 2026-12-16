using Microsoft.Extensions.AI;

namespace PlanForge.Agents.Abstractions.ExternalTools;

/// <summary>One external tool, as the host hands it to the library.</summary>
/// <param name="SourceName">The source (for example the MCP server name) the tool belongs to. It prefixes the tool name the model sees.</param>
/// <param name="Function">The tool itself. Its <see cref="AITool.Name"/> is the tool's own name, without the source prefix.</param>
/// <param name="AllowedUrlHosts">
/// The hosts a URL argument of the tool may point to (exact, case-insensitive, no scheme or port). An empty list
/// rejects every URL argument.
/// </param>
public sealed record ExternalTool(string SourceName, AIFunction Function, IReadOnlyList<string> AllowedUrlHosts);
