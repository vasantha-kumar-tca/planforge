namespace ReqMapper.Agents;

/// <summary>
/// The names a host needs to see the library's traces. The library only creates activities; the host decides whether anything
/// listens (for example with OpenTelemetry's <c>AddSource</c>). Spans carry ids, names, enums and numbers, never document text,
/// prompts or model answers.
/// </summary>
public static class ReqMapperAgentsTelemetry
{
    /// <summary>The <see cref="System.Diagnostics.ActivitySource"/> name of the workflow stage, agent step and external tool call spans.</summary>
    public const string ActivitySourceName = "ReqMapper.Agents";
}
