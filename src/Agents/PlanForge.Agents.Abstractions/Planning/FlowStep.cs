namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>One numbered message of a <see cref="SequenceFlow"/>.</summary>
/// <param name="Number">The position in the flow, from 1. Set by C#, never by the model.</param>
/// <param name="From">The part that sends the message.</param>
/// <param name="To">The part that receives it. Equal to <paramref name="From"/> for a <see cref="FlowStepKind.Self"/> step.</param>
/// <param name="Label">What happens, for example "Submit order".</param>
/// <param name="Kind">How the step is drawn.</param>
public sealed record FlowStep(int Number, DiagramElementRef From, DiagramElementRef To, string Label, FlowStepKind Kind);
