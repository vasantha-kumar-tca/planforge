namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>A user role around the solution, kept only when a verified quote names it.</summary>
/// <param name="Name">The role, for example "Customer".</param>
/// <param name="Description">A short description.</param>
/// <param name="Evidence">The verified passages that name the role.</param>
public sealed record ContextPerson(string Name, string Description, IReadOnlyList<Evidence> Evidence);
