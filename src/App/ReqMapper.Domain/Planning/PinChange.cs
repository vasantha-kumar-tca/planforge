namespace ReqMapper.Domain.Planning;

/// <summary>
/// One task pin that changed in a plan version: the task was pinned to a person, moved to another person, or
/// unpinned. A pin that did not exist has no <see cref="FromMemberId"/>; an unpin has no <see cref="ToMemberId"/>.
/// The task is named by the ID the plan gave it (<c>T3</c>) and the people by their team member IDs. Whether the
/// pin is allowed is checked where the user asks for it, against the plan the version came from.
/// </summary>
public sealed record PinChange
{
    public PinChange(string taskId, Guid? fromMemberId, Guid? toMemberId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        if (fromMemberId == toMemberId)
        {
            throw new ArgumentException("A pin change must change who the task is pinned to.", nameof(toMemberId));
        }

        TaskId = taskId;
        FromMemberId = fromMemberId;
        ToMemberId = toMemberId;
    }

    public string TaskId { get; }

    /// <summary><see langword="null"/> when the task was not pinned before.</summary>
    public Guid? FromMemberId { get; }

    /// <summary><see langword="null"/> when the task is no longer pinned.</summary>
    public Guid? ToMemberId { get; }
}
