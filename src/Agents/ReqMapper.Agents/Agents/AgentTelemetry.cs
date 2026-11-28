using System.Diagnostics;

namespace ReqMapper.Agents.Agents;

/// <summary>The library's OpenTelemetry source. The host opts in by listening to <see cref="SourceName"/>.</summary>
internal static class AgentTelemetry
{
    public const string SourceName = "ReqMapper.Agents";

    public static readonly ActivitySource Source = new(SourceName);
}
