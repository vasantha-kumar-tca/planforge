namespace ReqMapper.Agents.ExternalTools;

/// <summary>
/// The limits the library applies to every external tool call (ADR 0015). The host binds them under
/// <c>ReqMapperAgents:ExternalTools</c>. They bound the time, the number and the size of calls, whatever server the tools come from.
/// </summary>
public sealed class ExternalToolLimitsOptions
{
    /// <summary>The longest <see cref="CallTimeout"/> a host may configure.</summary>
    public static readonly TimeSpan MaxCallTimeout = TimeSpan.FromMinutes(2);

    /// <summary>How long one external tool call may take before it is cancelled and counts as failed. The default is 20 seconds.</summary>
    public TimeSpan CallTimeout { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>How many external tool calls one agent step may make; later calls are refused. The default is 5.</summary>
    public int MaxCallsPerStep { get; set; } = 5;

    /// <summary>The most characters the string arguments of one call may have together; a longer call is refused. The default is 500.</summary>
    public int MaxArgumentCharacters { get; set; } = 500;

    /// <summary>The most characters of a tool result the model sees; a longer result is cut. The default is 8000.</summary>
    public int MaxResultCharacters { get; set; } = 8000;

    /// <summary>The most characters of the target shown for a call, such as a search phrase; a longer one is cut with an ellipsis. The default is 80.</summary>
    public int MaxDisplayTargetLength { get; set; } = 80;
}
