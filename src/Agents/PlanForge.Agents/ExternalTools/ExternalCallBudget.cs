namespace PlanForge.Agents.ExternalTools;

/// <summary>
/// How many external tool calls the Solution Architect may make (ADR 0068). The budget grows with the number of capabilities (the layers to fill)
/// the documents state, from the base <see cref="ExternalToolLimitsOptions.MaxCallsPerStep"/> up to
/// <see cref="ExternalToolLimitsOptions.MaxCallsPerStepCeiling"/>. Pure, so it is unit tested.
/// </summary>
internal static class ExternalCallBudget
{
    /// <summary>
    /// The budget: <c>min(ceiling, base + callsPerExpectedChoice × min(expectedChoices, maxChoices))</c>.
    /// </summary>
    /// <param name="limits">The configured limits.</param>
    /// <param name="expectedChoices">How many capabilities the documents state; each stands for a layer the Solution Architect must fill.</param>
    /// <param name="maxChoices">The most choices a blueprint may have; more expected choices do not raise the budget further.</param>
    public static int For(ExternalToolLimitsOptions limits, int expectedChoices, int maxChoices)
    {
        ArgumentNullException.ThrowIfNull(limits);

        int counted = Math.Clamp(expectedChoices, 0, maxChoices);

        return Math.Min(limits.MaxCallsPerStepCeiling, limits.MaxCallsPerStep + (limits.CallsPerExpectedChoice * counted));
    }
}
