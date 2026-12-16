using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.TaskDecomposer;
using PlanForge.Agents.Blueprint;
using PlanForge.Agents.Tasks;
using PlanForge.Agents.Tests.TestDoubles;

namespace PlanForge.Agents.Tests.TestData;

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

    /// <summary>One epic holding one story that holds <paramref name="tasks"/>.</summary>
    public static PlanHierarchyProposal Proposal(params ProposedTask[] tasks) => Tree(Epic("e1", Story("s1", tasks)));

    public static ProposedEpic Epic(string key, params ProposedStory[] stories) => new(key, $"Epic {key}", null, stories);

    public static ProposedStory Story(string key, params ProposedTask[] tasks) => new(key, $"Story {key}", null, tasks);

    public static PlanHierarchyProposal Tree(params ProposedEpic[] epics) => new(epics);

    public static PlanHierarchyVerification VerifyTree(params ProposedEpic[] epics) =>
        PlanHierarchyVerifier.Verify(Tree(epics), Blueprint, Vocabulary, Policy);

    public static PlanHierarchyVerification Verify(params ProposedTask[] tasks) =>
        PlanHierarchyVerifier.Verify(Proposal(tasks), Blueprint, Vocabulary, Policy);

    private static TechChoice Choice(string layer, string technology, string skill) =>
        new(layer, technology, skill, PoolBuilder.Key(skill), OriginTag.PoolAligned, 1, false, "Because.", [], null);
}
