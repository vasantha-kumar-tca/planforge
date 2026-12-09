namespace ReqMapper.Agents.Agents.IntakeChecker;

/// <summary>
/// The decision of the scope check, in pure C#. The model only proposes a verdict; this policy decides whether
/// planning goes on and cleans every text a user will see: trimmed, bounded and never fewer than the minimum.
/// </summary>
internal static class IntakeVerdictPolicy
{
    public static IntakeDecision Decide(IntakeVerdict verdict)
    {
        ArgumentNullException.ThrowIfNull(verdict);

        return verdict.DescribesSomethingToBuild
            ? new IntakeDecision.Proceed()
            : new IntakeDecision.Clarify(CleanSummary(verdict.Summary), CleanQuestions(verdict.Questions));
    }

    private static string CleanSummary(string? summary)
    {
        string trimmed = summary?.Trim() ?? string.Empty;

        return trimmed.Length == 0
            ? IntakeFallbackQuestions.FallbackSummary
            : trimmed[..Math.Min(trimmed.Length, IntakeLimits.MaxSummaryCharacters)].TrimEnd();
    }

    private static List<string> CleanQuestions(IReadOnlyList<string>? proposed)
    {
        List<string> questions = [.. (proposed ?? [])
            .Select(question => question?.Trim() ?? string.Empty)
            .Where(question => question.Length > 0 && question.Length <= IntakeLimits.MaxQuestionCharacters)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(IntakeLimits.MaxQuestions)];

        foreach (string fallback in IntakeFallbackQuestions.All)
        {
            if (questions.Count >= IntakeLimits.MinQuestions)
            {
                break;
            }

            if (!questions.Contains(fallback, StringComparer.OrdinalIgnoreCase))
            {
                questions.Add(fallback);
            }
        }

        return questions;
    }
}
