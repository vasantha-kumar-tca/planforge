namespace PlanForge.Domain.Results;

/// <summary>One expected failure: a stable code, a message for people, and where it applies.</summary>
/// <param name="Code">Stable identifier such as <c>ResourcePool.NameRequired</c>.</param>
/// <param name="Message">Text that can be shown to the user.</param>
/// <param name="Type">The kind of failure.</param>
/// <param name="Target">
/// The domain property path the error is about, such as <c>Skills[1].Proficiency</c>, or
/// <see langword="null"/> when the error is not about one input.
/// </param>
public sealed record ResultError(string Code, string Message, ErrorType Type, string? Target = null);
