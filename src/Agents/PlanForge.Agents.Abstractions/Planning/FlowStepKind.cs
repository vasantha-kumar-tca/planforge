namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>How one step of a <see cref="SequenceFlow"/> is drawn.</summary>
public enum FlowStepKind
{
    /// <summary>One part asks another to do something.</summary>
    Call,

    /// <summary>One part answers an earlier call.</summary>
    Reply,

    /// <summary>A step inside one part; both ends are the same element.</summary>
    Self,
}
