using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Tests.TestData;

/// <summary>Short builders for allocation tests. Member numbers become ordered ids, so tie-breaks are easy to read.</summary>
internal static class AllocationBuilder
{
    public const int Weeks = 1;

    /// <summary>A policy with ceiling 1 so available hours equal weekly capacity, and a 4 hour minimum portion.</summary>
    public static AllocationPolicy Policy { get; } = new(CapacityCeiling: 1m, MinimumSplitHours: 4m, MaxTaskHours: 400m);

    public static MemberId Id(int number) => new(new Guid(number, 0, 0, new byte[8]));

    /// <summary>A member with the given hours per week, no leave, and skills at proficiency 3.</summary>
    public static MemberAvailability Person(int number, decimal weeklyHours, params string[] skills) =>
        new(Id(number), [.. skills.Select(skill => new SkillLevel(PoolBuilder.Key(skill), 3))], weeklyHours, 0m);

    public static MemberAvailability Person(int number, decimal weeklyHours, decimal leaveHours, params (string Skill, int Proficiency)[] skills) =>
        new(Id(number), [.. skills.Select(skill => new SkillLevel(PoolBuilder.Key(skill.Skill), skill.Proficiency))], weeklyHours, leaveHours);

    public static PlanTask Task(string taskId, string skill, decimal hours, int minimumProficiency = 1, string storyId = "S1.1") =>
        new(taskId, storyId, $"Task {taskId}", "Backend", skill, PoolBuilder.Key(skill), minimumProficiency, hours, []);

    public static PoolAvailability Pool(params MemberAvailability[] members) => new(members, []);

    public static PoolAvailability Pool(IReadOnlyList<ConfirmedAliasGroup> groups, params MemberAvailability[] members) => new(members, groups);

    public static AllocationRequest Request(PoolAvailability pool, params PlanTask[] tasks) =>
        new(tasks, pool, Policy, Weeks, []);
}
