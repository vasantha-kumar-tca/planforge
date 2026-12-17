namespace PlanForge.Agents.ExternalTools;

/// <summary>
/// The limits the library applies to every external tool call (ADR 0015). The host binds them under
/// <c>PlanForgeAgents:ExternalTools</c>. They bound the time, the number and the size of calls, whatever server the tools come from.
/// </summary>
public sealed class ExternalToolLimitsOptions
{
    /// <summary>The longest <see cref="CallTimeout"/> a host may configure.</summary>
    public static readonly TimeSpan MaxCallTimeout = TimeSpan.FromMinutes(2);

    /// <summary>The largest <see cref="CallsPerExpectedChoice"/> a host may configure.</summary>
    public const int MaxCallsPerExpectedChoice = 3;

    /// <summary>The largest <see cref="MaxCallsPerStepCeiling"/> a host may configure.</summary>
    public const int MaxAllowedCallsPerStepCeiling = 30;

    /// <summary>The largest reference count a host may configure for a choice or a narrative.</summary>
    public const int MaxAllowedReferences = 5;

    /// <summary>How long one external tool call may take before it is cancelled and counts as failed. The default is 20 seconds.</summary>
    public TimeSpan CallTimeout { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>How many external tool calls one agent step may make; later calls are refused. The default is 5. For the Solution Architect it is the base that <see cref="CallsPerExpectedChoice"/> grows (ADR 0068).</summary>
    public int MaxCallsPerStep { get; set; } = 5;

    /// <summary>How many extra calls the Solution Architect may make for each capability the documents state (each is a layer to fill), up to <see cref="MaxCallsPerStepCeiling"/>. 0 keeps the fixed budget. The default is 1; the range is 0 to <see cref="MaxCallsPerExpectedChoice"/>.</summary>
    public int CallsPerExpectedChoice { get; set; } = 1;

    /// <summary>The most calls the scaled Solution Architect budget may reach. It is not less than <see cref="MaxCallsPerStep"/> and at most <see cref="MaxAllowedCallsPerStepCeiling"/>. The default is 15.</summary>
    public int MaxCallsPerStepCeiling { get; set; } = 15;

    /// <summary>The most documentation pages one blueprint choice keeps; the range is 1 to <see cref="MaxAllowedReferences"/>. The default is 3.</summary>
    public int MaxReferencesPerChoice { get; set; } = 3;

    /// <summary>The most documentation pages one risk narrative keeps; the range is 1 to <see cref="MaxAllowedReferences"/>. The default is 2.</summary>
    public int MaxReferencesPerNarrative { get; set; } = 2;

    /// <summary>The most characters the string arguments of one call may have together; a longer call is refused. The default is 500.</summary>
    public int MaxArgumentCharacters { get; set; } = 500;

    /// <summary>The most characters of a tool result the model sees; a longer result is cut. The default is 8000.</summary>
    public int MaxResultCharacters { get; set; } = 8000;

    /// <summary>The most characters of the target shown for a call, such as a search phrase; a longer one is cut with an ellipsis. The default is 80.</summary>
    public int MaxDisplayTargetLength { get; set; } = 80;
}
