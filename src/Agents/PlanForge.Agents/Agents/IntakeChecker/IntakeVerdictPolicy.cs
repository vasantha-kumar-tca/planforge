using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>
/// The decision of the intake check, in pure C#. The model only proposes a verdict; this policy decides whether
/// planning goes on. Order: not buildable, then different products (two or more checked products), then
/// conflicting documents (one or more checked conflicts), else proceed. Every text a user will see is cleaned,
/// bounded and never fewer than the minimum.
/// </summary>
internal static class IntakeVerdictPolicy
{
    public static IntakeDecision Decide(IntakeVerdict verdict, IntakeSample sample)
    {
        ArgumentNullException.ThrowIfNull(verdict);
        ArgumentNullException.ThrowIfNull(sample);

        if (!verdict.IsBuildable)
        {
            return new IntakeDecision.Clarify(ClarificationReason.NotBuildable, CleanSummary(verdict.Summary), CleanQuestions(verdict.Questions));
        }

        IntakeFindings findings = IntakeFindingValidator.Validate(verdict, sample);
        if (findings.Products.Count >= 2)
        {
            return IntakeClarificationComposer.DifferentProducts(findings.Products, sample);
        }

        return findings.Conflicts.Count > 0
            ? IntakeClarificationComposer.Conflicting(findings.Conflicts, sample)
            : new IntakeDecision.Proceed();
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
