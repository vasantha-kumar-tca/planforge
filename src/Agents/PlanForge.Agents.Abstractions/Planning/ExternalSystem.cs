namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>A system outside the proposed solution, kept only when a verified quote names it.</summary>
/// <param name="Name">The system, for example "Payment gateway".</param>
/// <param name="Description">A short description.</param>
/// <param name="Evidence">The verified passages that name the system.</param>
public sealed record ExternalSystem(string Name, string Description, IReadOnlyList<Evidence> Evidence);
