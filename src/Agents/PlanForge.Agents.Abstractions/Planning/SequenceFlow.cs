namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>One key user journey from the requirements, as an ordered list of messages between parts.</summary>
/// <param name="Name">The journey, for example "Customer places an order".</param>
/// <param name="Actor">The person or external system that starts the journey.</param>
/// <param name="Steps">The messages, in order, numbered from 1.</param>
/// <param name="Evidence">The verified passages that name the actor.</param>
public sealed record SequenceFlow(
    string Name, DiagramElementRef Actor, IReadOnlyList<FlowStep> Steps, IReadOnlyList<Evidence> Evidence);
