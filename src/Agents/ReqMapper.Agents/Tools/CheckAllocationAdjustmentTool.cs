using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Allocation;

namespace ReqMapper.Agents.Tools;

/// <summary>One pin as <c>check_allocation_adjustment</c> reads it.</summary>
/// <param name="TaskId">The task to give away, as listed in the allocation.</param>
/// <param name="MemberId">The member's id, as listed in the pool.</param>
internal sealed record PinArgument(string TaskId, string MemberId);

/// <summary>How the hours of one member would change.</summary>
/// <param name="MemberId">The member's id.</param>
/// <param name="FromHours">Assigned hours now.</param>
/// <param name="ToHours">Assigned hours if the adjustment were applied.</param>
internal sealed record HoursChangeResult(string MemberId, decimal FromHours, decimal ToHours);

/// <summary>A task that would change hands.</summary>
/// <param name="TaskId">The task.</param>
/// <param name="NewMemberId">Who would hold it afterwards.</param>
internal sealed record MovedTaskResult(string TaskId, string NewMemberId);

/// <summary>What <c>check_allocation_adjustment</c> returns for a usable argument.</summary>
/// <param name="Accepted">Whether the adjustment fits capacity and skills and changes the allocation.</param>
/// <param name="Reason">The <see cref="RejectionReason"/> when refused, otherwise <see langword="null"/>.</param>
/// <param name="AffectedTaskId">The task behind a refusal, when there is one.</param>
/// <param name="HoursChanges">The members whose hours change.</param>
/// <param name="NewlyAssignedTaskIds">Tasks that would get an assignee.</param>
/// <param name="MovedTasks">Tasks that would change hands.</param>
internal sealed record AdjustmentCheckResult(
    bool Accepted,
    string? Reason,
    string? AffectedTaskId,
    IReadOnlyList<HoursChangeResult> HoursChanges,
    IReadOnlyList<string> NewlyAssignedTaskIds,
    IReadOnlyList<MovedTaskResult> MovedTasks);

/// <summary>
/// The tool <c>check_allocation_adjustment</c>: asks <see cref="AllocationSuggestionChecker"/> whether pinning some
/// whole tasks to named members would fit capacity and skills. An unusable argument returns an error result that names
/// the rule, never an exception. The reviewer checks every suggestion again, so the tool only helps the model.
/// </summary>
internal static class CheckAllocationAdjustmentTool
{
    /// <summary>The name the model calls the tool by.</summary>
    public const string Name = "check_allocation_adjustment";

    /// <summary>Creates the tool over one review's allocation input and the allocation C# computed from it.</summary>
    public static AIFunction Create(AllocationSuggestionChecker checker, AllocationRequest input, AllocationResult current)
    {
        ArgumentNullException.ThrowIfNull(checker);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(current);

        return AIFunctionFactory.Create(
            ([Description("The pins to try. Each gives one whole task to one member, by the ids listed in the allocation.")] IReadOnlyList<PinArgument> pins) =>
                Check(checker, input, current, pins),
            Name,
            "Checks whether giving whole tasks to named members would fit their skills and available hours without leaving another assigned task "
            + "unassigned or overriding a pin the user set. Call it for every change you want to suggest, before you answer. "
            + "Returns accepted, reason (when refused), affectedTaskId, hoursChanges, newlyAssignedTaskIds and movedTasks, "
            + "or an error that names the rule an argument broke.");
    }

    /// <summary>Checks the adjustment, or returns the error for an unusable argument.</summary>
    public static object Check(AllocationSuggestionChecker checker, AllocationRequest input, AllocationResult current, IReadOnlyList<PinArgument>? pins)
    {
        ArgumentNullException.ThrowIfNull(checker);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(current);

        if (pins is null || pins.Count == 0)
        {
            return new ToolError("pins must list at least one pin.");
        }

        if (pins.Count > AllocationReviewLimits.MaxPinsPerSuggestion)
        {
            return new ToolError($"pins must list at most {AllocationReviewLimits.MaxPinsPerSuggestion} pins.");
        }

        if (pins.Any(pin => pin is null || string.IsNullOrWhiteSpace(pin.TaskId)))
        {
            return new ToolError("every pin needs a non-empty taskId.");
        }

        if (pins.Select(pin => TaskIdNormaliser.Normalise(pin.TaskId)).Distinct(StringComparer.Ordinal).Count() != pins.Count)
        {
            return new ToolError("a task may be pinned only once.");
        }

        List<TaskPin> parsed = [];
        foreach (PinArgument pin in pins)
        {
            if (!Guid.TryParse(pin.MemberId, out Guid memberId))
            {
                return new ToolError($"memberId '{pin.MemberId}' is not a member id from the pool.");
            }

            parsed.Add(new TaskPin(TaskIdNormaliser.Normalise(pin.TaskId), new MemberId(memberId)));
        }

        return ToResult(checker.Check(input, current, parsed));
    }

    private static AdjustmentCheckResult ToResult(SuggestionCheck check) =>
        new(
            check.Accepted,
            check.Reason?.ToString(),
            check.AffectedTaskId,
            [.. check.HoursChanges.Select(change => new HoursChangeResult(Text(change.MemberId), change.FromHours, change.ToHours))],
            check.NewlyAssignedTaskIds,
            [.. check.MovedTasks.Select(moved => new MovedTaskResult(moved.TaskId, Text(moved.NewMemberId)))]);

    private static string Text(MemberId memberId) => memberId.Value.ToString("D", CultureInfo.InvariantCulture);
}
