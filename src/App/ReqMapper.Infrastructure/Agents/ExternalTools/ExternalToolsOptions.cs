namespace ReqMapper.Infrastructure.Agents.ExternalTools;

/// <summary>
/// The external tool servers the agents may use (ADR 0015). Bound from <c>ExternalTools</c>. With no server the
/// feature is off and nothing in this folder is registered. The limits of a call (timeout, budget, caps) are the
/// library's, in <c>ReqMapperAgents:ExternalTools</c>.
/// </summary>
public sealed class ExternalToolsOptions
{
    public const string SectionName = "ExternalTools";

    /// <summary>The servers by name. The name prefixes every tool the model sees, so it follows the tool-name pattern.</summary>
    public Dictionary<string, ExternalToolServerOptions> Servers { get; init; } = new(StringComparer.Ordinal);
}
