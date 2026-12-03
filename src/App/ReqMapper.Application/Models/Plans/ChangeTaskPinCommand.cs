namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// Pins one task to a person, moves its pin to another person, or removes its pin (<paramref name="MemberId"/> is
/// <see langword="null"/>), which makes a new plan version. The filter shapes the answer only.
/// </summary>
public sealed record ChangeTaskPinCommand(Guid ProjectId, Guid VersionId, string? TaskId, Guid? MemberId, PlanFilterRequest Filter);
