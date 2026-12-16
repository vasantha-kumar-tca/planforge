namespace PlanForge.Domain.Planning;

/// <summary>
/// One checked staffing change that made a plan version through the What-If chat: leave, a new weekly capacity, a
/// person or placeholder added, a person removed, or a pin set or cleared. The people are named by their team member
/// IDs and the task by the ID the plan gave it (<c>T3</c>); hours were worked out by the application, never by the model.
/// Use one factory per kind. The public constructor exists so a stored change can be read back; it applies the same guards.
/// </summary>
public sealed record WhatIfChange
{
    public WhatIfChange(
        WhatIfChangeKind kind,
        Guid memberId,
        string? taskId,
        decimal? leaveWeeks,
        decimal? leaveHours,
        decimal? fromWeeklyHours,
        decimal? toWeeklyHours,
        string? placeholderLabel)
    {
        if (memberId == Guid.Empty)
        {
            throw new ArgumentException("A what-if change names a person.", nameof(memberId));
        }

        Kind = kind;
        MemberId = memberId;
        TaskId = taskId;
        LeaveWeeks = leaveWeeks;
        LeaveHours = leaveHours;
        FromWeeklyHours = fromWeeklyHours;
        ToWeeklyHours = toWeeklyHours;
        PlaceholderLabel = placeholderLabel;
        GuardKind();
    }

    public WhatIfChangeKind Kind { get; }

    /// <summary>The person the change is about; for a placeholder, the new ID made for it.</summary>
    public Guid MemberId { get; }

    /// <summary>The task of a pin or unpin; <see langword="null"/> for the other kinds.</summary>
    public string? TaskId { get; }

    /// <summary>The leave as the user said it, when they said it in weeks.</summary>
    public decimal? LeaveWeeks { get; }

    /// <summary>The hours the leave takes off the person's available hours.</summary>
    public decimal? LeaveHours { get; }

    public decimal? FromWeeklyHours { get; }

    /// <summary>The new weekly hours of a capacity change, or the weekly hours of an added person.</summary>
    public decimal? ToWeeklyHours { get; }

    public string? PlaceholderLabel { get; }

    public static WhatIfChange Leave(Guid memberId, decimal leaveHours, decimal? leaveWeeks) =>
        new(WhatIfChangeKind.Leave, memberId, null, leaveWeeks, leaveHours, null, null, null);

    public static WhatIfChange WeeklyCapacity(Guid memberId, decimal fromWeeklyHours, decimal toWeeklyHours) =>
        new(WhatIfChangeKind.WeeklyCapacity, memberId, null, null, null, fromWeeklyHours, toWeeklyHours, null);

    public static WhatIfChange AddMember(Guid memberId, decimal weeklyHours) =>
        new(WhatIfChangeKind.AddMember, memberId, null, null, null, null, weeklyHours, null);

    public static WhatIfChange AddPlaceholder(Guid memberId, string label, decimal weeklyHours) =>
        new(WhatIfChangeKind.AddPlaceholder, memberId, null, null, null, null, weeklyHours, label);

    public static WhatIfChange RemoveMember(Guid memberId) =>
        new(WhatIfChangeKind.RemoveMember, memberId, null, null, null, null, null, null);

    public static WhatIfChange Pin(string taskId, Guid memberId) =>
        new(WhatIfChangeKind.Pin, memberId, taskId, null, null, null, null, null);

    /// <summary>Clears the pin of <paramref name="taskId"/>; <paramref name="previousMemberId"/> is who it was pinned to.</summary>
    public static WhatIfChange Unpin(string taskId, Guid previousMemberId) =>
        new(WhatIfChangeKind.Unpin, previousMemberId, taskId, null, null, null, null, null);

    private void GuardKind()
    {
        switch (Kind)
        {
            case WhatIfChangeKind.Leave:
                ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(LeaveHours ?? 0m, 0m);
                if (LeaveWeeks is <= 0m)
                {
                    throw new ArgumentOutOfRangeException(nameof(LeaveWeeks), "Leave weeks must be above zero.");
                }

                break;
            case WhatIfChangeKind.WeeklyCapacity:
                GuardWeeklyHours(FromWeeklyHours, nameof(FromWeeklyHours));
                GuardWeeklyHours(ToWeeklyHours, nameof(ToWeeklyHours));
                break;
            case WhatIfChangeKind.AddMember:
                GuardWeeklyHours(ToWeeklyHours, nameof(ToWeeklyHours));
                break;
            case WhatIfChangeKind.AddPlaceholder:
                ArgumentException.ThrowIfNullOrWhiteSpace(PlaceholderLabel);
                GuardWeeklyHours(ToWeeklyHours, nameof(ToWeeklyHours));
                break;
            case WhatIfChangeKind.RemoveMember:
                break;
            case WhatIfChangeKind.Pin:
            case WhatIfChangeKind.Unpin:
                ArgumentException.ThrowIfNullOrWhiteSpace(TaskId);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Unknown what-if change kind.");
        }
    }

    private static void GuardWeeklyHours(decimal? hours, string name)
    {
        if (hours is null)
        {
            throw new ArgumentNullException(name, "This kind of change needs the hours.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(hours.Value, name);
    }
}
