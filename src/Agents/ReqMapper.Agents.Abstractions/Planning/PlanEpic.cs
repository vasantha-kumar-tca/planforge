namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>A capability area of the plan. An epic holds stories.</summary>
/// <param name="EpicId">The identifier of the epic within the plan, for example <c>E1</c>.</param>
/// <param name="Title">A short title.</param>
/// <param name="Description">One plain sentence about the epic, or <see langword="null"/> when there is none.</param>
public sealed record PlanEpic(string EpicId, string Title, string? Description);
