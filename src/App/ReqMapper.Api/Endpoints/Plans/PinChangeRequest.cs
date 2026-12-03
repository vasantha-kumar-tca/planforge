namespace ReqMapper.Api.Endpoints.Plans;

/// <summary>
/// The body of a pin change: the task and the person it is pinned to. A missing or null <c>memberId</c> removes the
/// task's pin. A missing task ID is passed on as null, which the use case rejects with its own error.
/// </summary>
internal sealed record PinChangeRequest(string? TaskId, Guid? MemberId);
