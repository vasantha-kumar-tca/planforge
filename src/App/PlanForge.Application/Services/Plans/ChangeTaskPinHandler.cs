using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Plans;

/// <summary>
/// Pins one task to a person, moves its pin to another person, or unpins it, as a new plan version. The whole plan
/// is allocated again with the pin; the allocator keeps a pinned task whole with its person or leaves it unassigned
/// with a reason, and never re-routes it. The person must be in the pool the version was made with. Only the latest
/// version can be changed (VersionStale otherwise). The filter only shapes the answer.
/// </summary>
public sealed class ChangeTaskPinHandler(NextPlanVersionWriter writer)
{
    public async Task<Result<PlanVersionResponse>> HandleAsync(ChangeTaskPinCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.TaskId))
        {
            return Result.Failure<PlanVersionResponse>(PlanVersionErrors.PinTaskIdRequired);
        }

        Result<PlanBreakdownFilter> filter = PlanFilterRequestValidator.Validate(command.Filter);
        if (filter.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(filter.Errors);
        }

        Result<StoredPlanVersion> stored = await writer.FindAsync(command.ProjectId, command.VersionId, cancellationToken);
        if (stored.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(stored.Errors);
        }

        PlanContent content = stored.Value.Content;
        Result<PinChange> change = Check(command.TaskId, command.MemberId, content);
        if (change.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(change.Errors);
        }

        return await writer.SaveAsync(
            stored.Value,
            content.Tasks,
            PinsAfter(content.Pins, change.Value),
            (current, now) => current.CreateNextWithPins([change.Value], null, now),
            filter.Value,
            cancellationToken);
    }

    private static Result<PinChange> Check(string taskId, Guid? memberId, PlanContent content)
    {
        if (content.Tasks.All(task => task.TaskId != taskId))
        {
            return Result.Failure<PinChange>(PlanVersionErrors.UnknownTask(taskId));
        }

        if (memberId is not null && content.Pool.Members.All(member => member.MemberId.Value != memberId))
        {
            return Result.Failure<PinChange>(PlanVersionErrors.UnknownMember(memberId.Value));
        }

        Guid? current = content.Pins.FirstOrDefault(pin => pin.TaskId == taskId)?.MemberId.Value;
        if (current == memberId)
        {
            return Result.Failure<PinChange>(memberId is null ? PlanVersionErrors.TaskNotPinned : PlanVersionErrors.PinUnchanged);
        }

        return Result.Success(new PinChange(taskId, current, memberId));
    }

    private static List<TaskPin> PinsAfter(IReadOnlyList<TaskPin> pins, PinChange change)
    {
        List<TaskPin> after = [.. pins.Where(pin => pin.TaskId != change.TaskId)];
        if (change.ToMemberId is { } memberId)
        {
            after.Add(new TaskPin(change.TaskId, new MemberId(memberId)));
        }

        return after;
    }
}
