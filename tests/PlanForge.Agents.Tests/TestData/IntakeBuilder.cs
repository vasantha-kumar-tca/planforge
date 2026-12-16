using PlanForge.Agents.Agents.IntakeChecker;

namespace PlanForge.Agents.Tests.TestData;

/// <summary>Builders for the intake check tests: a sample of named documents and the verdicts a model could propose.</summary>
internal static class IntakeBuilder
{
    /// <summary>A sample with one document per file name, numbered from 1.</summary>
    public static IntakeSample Sample(params string[] fileNames) =>
        new([.. fileNames.Select((name, index) => new IntakeSampleDocument(index + 1, name, [$"Text of {name}."]))]);

    public static IntakeProduct Product(string name, params int[] documents) => new(name, documents);

    public static IntakeConflict Conflict(IntakeConflictTopic topic, string description, params int[] documents) => new(topic, description, documents);

    public static IntakeVerdict Buildable(IEnumerable<IntakeProduct>? products = null, IEnumerable<IntakeConflict>? conflicts = null) =>
        new(true, "A system.", [], [.. products ?? []], [.. conflicts ?? []]);

    public static IntakeVerdict NotBuildable(string summary = "A poem.", params string[] questions) =>
        new(false, summary, questions, [], []);
}
