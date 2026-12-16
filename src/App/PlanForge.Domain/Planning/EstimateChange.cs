namespace PlanForge.Domain.Planning;

/// <summary>
/// The one edit that made a plan version: the user changed the hours of one task. The task is named by the ID the
/// plan gave it (<c>T3</c>). Whether the hours are allowed is checked where the user enters them, against the
/// policy the plan was made with.
/// </summary>
public sealed record EstimateChange
{
    public EstimateChange(string taskId, decimal fromHours, decimal toHours)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(fromHours, 0m);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(toHours, 0m);

        TaskId = taskId;
        FromHours = fromHours;
        ToHours = toHours;
    }

    public string TaskId { get; }

    public decimal FromHours { get; }

    public decimal ToHours { get; }
}
