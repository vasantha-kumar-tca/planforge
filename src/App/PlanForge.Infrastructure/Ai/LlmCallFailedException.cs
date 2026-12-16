namespace PlanForge.Infrastructure.Ai;

/// <summary>
/// A model call failed. The message is fixed text with the failure's type name only: a provider's own message can
/// echo the prompt, and the telemetry client copies an exception message onto its span (ADR 0052). The provider's
/// exception stays as <see cref="Exception.InnerException"/> for the code that handles the failure.
/// </summary>
internal sealed class LlmCallFailedException(string agentName, Exception inner)
    : Exception($"The model call for '{agentName}' failed with {inner.GetType().Name}.", inner)
{
}
