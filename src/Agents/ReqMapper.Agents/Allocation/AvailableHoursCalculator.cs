using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Allocation;

/// <summary>
/// The hours of a member that the plan may assign: (weekly capacity x project weeks - leave) x capacity ceiling,
/// never below zero. The ceiling keeps a share of every member's time free for work the plan does not cover.
/// </summary>
internal static class AvailableHoursCalculator
{
    /// <summary>Calculates the hours <paramref name="member"/> can be assigned over the project.</summary>
    /// <param name="member">The member's weekly capacity and leave.</param>
    /// <param name="projectWeeks">The project length in weeks.</param>
    /// <param name="capacityCeiling">The share of the available hours that may be assigned, above 0 and at most 1.</param>
    public static decimal Calculate(MemberAvailability member, int projectWeeks, decimal capacityCeiling)
    {
        ArgumentNullException.ThrowIfNull(member);

        decimal afterLeave = (member.WeeklyCapacity * projectWeeks) - member.LeaveHours;

        return Math.Max(0m, afterLeave * capacityCeiling);
    }
}
