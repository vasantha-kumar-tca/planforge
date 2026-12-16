namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>The model's products and conflicts after <see cref="IntakeFindingValidator"/> checked them against the sample.</summary>
internal sealed record IntakeFindings(IReadOnlyList<CheckedProduct> Products, IReadOnlyList<CheckedConflict> Conflicts)
{
    public static IntakeFindings None { get; } = new([], []);
}

/// <summary>A product with a bounded name and at least one sampled document that no other product claims.</summary>
internal sealed record CheckedProduct(string Name, IReadOnlyList<int> Documents);

/// <summary>A conflict on a fixed topic between at least two different sampled documents.</summary>
internal sealed record CheckedConflict(IntakeConflictTopic Topic, string Description, IReadOnlyList<int> Documents);
