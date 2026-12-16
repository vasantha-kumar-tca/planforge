namespace PlanForge.Domain.Planning;

/// <summary>Why a planning run failed, stored with it so the screen can show the reason after a reload.</summary>
/// <param name="Code">Stable identifier such as <c>ChunksNotAnalysed</c>.</param>
/// <param name="Message">Text that can be shown to the user.</param>
public sealed record PlanningFailure(string Code, string Message);
