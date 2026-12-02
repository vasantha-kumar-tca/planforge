using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.TaskDecomposer;
using ReqMapper.Agents.Blueprint;
using ReqMapper.Agents.Tasks;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.TestData;

/// <summary>Builders for the Task Decomposer tests: an approved blueprint, the vocabulary it makes, and proposed tasks.</summary>
internal static class TaskBuilder
{
    public static PoolSkillIndex Pool { get; } = new(
        PoolBuilder.DemoTeam.Snapshot, [PoolBuilder.DemoTeam.DotNetFamily], new UpperCaseSkillNameNormaliser());

    /// <summary>Backend and Hosting skills the pool holds, and Frontend React, which nobody holds.</summary>
    public static TechBlueprint Blueprint { get; } = new(
    [
        Choice("Backend", "ASP.NET Core", "ASP.NET Core"),
        Choice("Frontend", "React", "React"),
        Choice("Hosting", "Azure App Service", "Azure"),
    ]);

    public static SkillVocabulary Vocabulary { get; } = new(Blueprint, Pool);

    public static AllocationPolicy Policy { get; } = new(CapacityCeiling: 0.85m, MinimumSplitHours: 8m, MaxTaskHours: 80m);

    public static ProposedTask Proposed(
        string key,
        string layer = "Backend",
        string skill = "ASP.NET Core",
        int proficiency = 3,
        decimal hours = 16m,
        params string[] dependsOn) =>
        new(key, $"Task {key}", layer, skill, proficiency, hours, dependsOn);

    public static TaskBreakdownProposal Proposal(params ProposedTask[] tasks) => new(tasks);

    public static TaskBreakdownVerification Verify(params ProposedTask[] tasks) =>
        TaskBreakdownVerifier.Verify(Proposal(tasks), Blueprint, Vocabulary, Policy);

    private static TechChoice Choice(string layer, string technology, string skill) =>
        new(layer, technology, skill, PoolBuilder.Key(skill), OriginTag.PoolAligned, 1, false, "Because.", [], null);
}
