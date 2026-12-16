using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>
/// Writes the summary and questions of the two document-level clarifications from fixed English templates, in pure C#.
/// The model contributes only bounded fragments (product name, conflict description); file names come from the sample.
/// Every text stays within <see cref="IntakeLimits"/>.
/// </summary>
internal static class IntakeClarificationComposer
{
    public static IntakeDecision.Clarify DifferentProducts(IReadOnlyList<CheckedProduct> products, IntakeSample sample)
    {
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(sample);

        List<(string Text, int Documents)> groups = [.. products.Select(product => (GroupText(product, sample), product.Documents.Count))];
        string summary = Summary(
            "These documents describe different products: ",
            ". One run plans one product.",
            "; ",
            groups);

        return new IntakeDecision.Clarify(
            ClarificationReason.DifferentProducts,
            summary,
            ["Which product should this project plan?", "Can the documents for the other products move to a project of their own?"]);
    }

    public static IntakeDecision.Clarify Conflicting(IReadOnlyList<CheckedConflict> conflicts, IntakeSample sample)
    {
        ArgumentNullException.ThrowIfNull(conflicts);
        ArgumentNullException.ThrowIfNull(sample);

        int[] involved = [.. conflicts.SelectMany(conflict => conflict.Documents).Distinct().Order()];
        List<(string Text, int Documents)> files = [.. involved.Select(number => (IntakeText.QuotedFileName(FileName(sample, number)), 1))];
        string topics = JoinWithAnd(conflicts.Select(conflict => TopicText(conflict.Topic)).Distinct());
        string summary = Summary(
            $"These documents contradict each other on {topics}: ",
            ".",
            ", ",
            files);

        List<string> questions = [.. conflicts.Select(conflict => Question(conflict, sample)).Distinct()];
        if (questions.Count < IntakeLimits.MinQuestions)
        {
            questions.Add("Is one of these documents out of date, and can it be removed?");
        }

        return new IntakeDecision.Clarify(ClarificationReason.ConflictingDocuments, summary, questions);
    }

    private static string GroupText(CheckedProduct product, IntakeSample sample)
    {
        string files = string.Join(", ", product.Documents.Select(number => IntakeText.QuotedFileName(FileName(sample, number))));

        return product.Name.Length == 0 ? files : $"{product.Name} in {files}";
    }

    /// <summary>Adds groups while the summary stays within the limit; the rest becomes "and n more documents". The first group is always shown, cut if it alone is too long.</summary>
    private static string Summary(string prefix, string suffix, string separator, List<(string Text, int Documents)> groups)
    {
        string best = Assemble(prefix, suffix, separator, groups, shown: 1);
        for (int shown = 2; shown <= groups.Count; shown++)
        {
            string candidate = Assemble(prefix, suffix, separator, groups, shown);
            if (candidate.Length > IntakeLimits.MaxSummaryCharacters)
            {
                break;
            }

            best = candidate;
        }

        return IntakeText.CutWithEllipsis(best, IntakeLimits.MaxSummaryCharacters);
    }

    private static string Assemble(string prefix, string suffix, string separator, List<(string Text, int Documents)> groups, int shown)
    {
        string listed = string.Join(separator, groups.Take(shown).Select(group => group.Text));
        int remaining = groups.Skip(shown).Sum(group => group.Documents);

        return remaining == 0
            ? $"{prefix}{listed}{suffix}"
            : $"{prefix}{listed}{separator}and {remaining} more documents{suffix}";
    }

    private static string Question(CheckedConflict conflict, IntakeSample sample)
    {
        string files = JoinWithAnd(conflict.Documents.Select(number => IntakeText.QuotedFileName(FileName(sample, number))));
        string head = $"{TopicLabel(conflict.Topic)}: {files} disagree.";
        const string Tail = " Which one is right?";

        int available = IntakeLimits.MaxQuestionCharacters - head.Length - Tail.Length - 1;
        if (conflict.Description.Length == 0 || available < 20)
        {
            return head.Length + Tail.Length <= IntakeLimits.MaxQuestionCharacters
                ? head + Tail
                : $"{TopicLabel(conflict.Topic)}: {conflict.Documents.Count} documents disagree.{Tail}";
        }

        return $"{head} {IntakeText.CutWithEllipsis(conflict.Description, available)}{Tail}";
    }

    private static string FileName(IntakeSample sample, int number) =>
        sample.Documents.First(document => document.Number == number).FileName;

    private static string JoinWithAnd(IEnumerable<string> items)
    {
        string[] list = [.. items];

        return list.Length < 2 ? string.Concat(list) : $"{string.Join(", ", list[..^1])} and {list[^1]}";
    }

    private static string TopicText(IntakeConflictTopic topic) => topic switch
    {
        IntakeConflictTopic.Budget => "budget",
        IntakeConflictTopic.Deadline => "deadline",
        IntakeConflictTopic.MandatedTechnology => "mandated technology",
        IntakeConflictTopic.Scope => "scope",
        _ => throw new ArgumentOutOfRangeException(nameof(topic), topic, "Unknown conflict topic."),
    };

    private static string TopicLabel(IntakeConflictTopic topic)
    {
        string text = TopicText(topic);

        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
