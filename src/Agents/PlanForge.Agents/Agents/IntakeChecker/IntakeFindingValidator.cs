namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>
/// Checks the model's products and conflicts against the sample, in pure C#. Only document numbers that are in the
/// sample count; a document belongs to at most one product; a conflict needs two different documents, so a document
/// that contradicts itself never counts. Names and descriptions are bounded. The model's grouping is never repaired:
/// a document it left out is ignored.
/// </summary>
internal static class IntakeFindingValidator
{
    public static IntakeFindings Validate(IntakeVerdict verdict, IntakeSample sample)
    {
        ArgumentNullException.ThrowIfNull(verdict);
        ArgumentNullException.ThrowIfNull(sample);

        if (sample.Documents.Count < 2)
        {
            return IntakeFindings.None;
        }

        HashSet<int> valid = [.. sample.Documents.Select(document => document.Number)];

        return new IntakeFindings(CheckProducts(verdict.Products, valid), CheckConflicts(verdict.Conflicts, valid));
    }

    private static List<CheckedProduct> CheckProducts(IReadOnlyList<IntakeProduct>? proposed, HashSet<int> valid)
    {
        HashSet<int> claimed = [];
        List<CheckedProduct> products = [];

        foreach (IntakeProduct product in proposed ?? [])
        {
            int[] documents = [.. (product?.Documents ?? []).Where(valid.Contains).Distinct().Where(claimed.Add)];
            if (documents.Length > 0)
            {
                products.Add(new CheckedProduct(IntakeText.Clean(product?.Name, IntakeLimits.MaxProductNameCharacters), documents));
            }
        }

        return products;
    }

    private static List<CheckedConflict> CheckConflicts(IReadOnlyList<IntakeConflict>? proposed, HashSet<int> valid)
    {
        HashSet<string> seen = [];
        List<CheckedConflict> conflicts = [];

        foreach (IntakeConflict? conflict in proposed ?? [])
        {
            int[] documents = [.. (conflict?.Documents ?? []).Where(valid.Contains).Distinct().Order()];
            if (conflict is null || !Enum.IsDefined(conflict.Topic) || documents.Length < 2 || !seen.Add($"{conflict.Topic}:{string.Join(',', documents)}"))
            {
                continue;
            }

            conflicts.Add(new CheckedConflict(conflict.Topic, IntakeText.Clean(conflict.Description, IntakeLimits.MaxConflictDescriptionCharacters), documents));
            if (conflicts.Count == IntakeLimits.MaxConflicts)
            {
                break;
            }
        }

        return conflicts;
    }
}
