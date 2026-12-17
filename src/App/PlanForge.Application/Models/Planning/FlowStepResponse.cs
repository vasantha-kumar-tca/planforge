namespace PlanForge.Application.Models.Planning;

/// <summary>One message of a flow. <paramref name="From"/> and <paramref name="To"/> index into the participants; <paramref name="Kind"/> is Call, Reply or Self.</summary>
public sealed record FlowStepResponse(int Number, int From, int To, string Label, string Kind);
