namespace PlanForge.Agents.Abstractions.Risk;

/// <summary>Why a task that blocks many others is a risk.</summary>
public enum BottleneckCause
{
    /// <summary>Only one member holds the skill at the needed level.</summary>
    SingleQualifiedMember,

    /// <summary>At least one assignee is overloaded.</summary>
    OverloadedAssignee,
}
