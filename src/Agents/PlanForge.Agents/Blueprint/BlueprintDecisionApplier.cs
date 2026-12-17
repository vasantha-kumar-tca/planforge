using System.Globalization;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Blueprint;

/// <summary>The outcome of applying a decision: the approved blueprint, or why the decision does not fit.</summary>
/// <param name="Blueprint">The approved blueprint, or <see langword="null"/> when the decision was rejected.</param>
/// <param name="Problem">Why it was rejected, or <see langword="null"/> on success.</param>
internal sealed record DecisionOutcome(TechBlueprint? Blueprint, string? Problem)
{
    public bool IsApplied => Blueprint is not null;
}

/// <summary>
/// Applies the user's swaps to the proposed blueprint. C# re-checks everything: the layer must exist, a mandated
/// technology is swapped only when the user confirmed it, and the pool count, gap and origin of a swapped choice are
/// recomputed. A swapped choice has no document evidence and keeps the proposal it replaced.
/// </summary>
internal static class BlueprintDecisionApplier
{
    /// <summary>The rationale of a choice the user made.</summary>
    public const string UserRationale = "Chosen by the user";

    public static DecisionOutcome Apply(TechBlueprint proposed, BlueprintDecision decision, PoolSkillIndex pool)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(pool);

        List<TechChoice> choices = [.. proposed.Choices];
        HashSet<string> swapped = new(StringComparer.OrdinalIgnoreCase);

        foreach (ChoiceSwap swap in decision.Swaps)
        {
            string layer = swap.Layer.Trim();
            int index = choices.FindIndex(choice => string.Equals(choice.Layer, layer, StringComparison.OrdinalIgnoreCase));
            string? problem = Check(swap, index < 0 ? null : choices[index], swapped, layer);
            if (problem is not null)
            {
                return new DecisionOutcome(Blueprint: null, problem);
            }

            choices[index] = Swap(choices[index], swap, pool);
        }

        return new DecisionOutcome(
            new TechBlueprint(choices) { ExternalTools = proposed.ExternalTools, Context = KeepFlowsConsistent(proposed.Context, choices) }, Problem: null);
    }

    // A flow made before flows existed (null) stays null; otherwise steps touching a layer that is gone are dropped.
    private static SystemContext? KeepFlowsConsistent(SystemContext? context, List<TechChoice> choices) =>
        context?.Flows is null ? context : context with { Flows = SequenceFlowVerifier.KeepConsistent(context.Flows, context, choices) };

    private static string? Check(ChoiceSwap swap, TechChoice? current, HashSet<string> swapped, string layer)
    {
        if (current is null)
        {
            return Line($"The blueprint has no layer '{layer}'.");
        }

        if (!swapped.Add(layer))
        {
            return Line($"The layer '{layer}' is swapped more than once.");
        }

        if (IsBadName(swap.Technology) || IsBadName(swap.SkillName))
        {
            return Line($"The swap for layer '{layer}' needs a technology and a skill name of 1 to {BlueprintVerifier.MaxNameLength} characters.");
        }

        return current.Origin == OriginTag.Mandated && !swap.MandatedSwapConfirmed
            ? Line($"The technology of layer '{layer}' is mandated; swapping it needs the user's confirmation.")
            : null;
    }

    private static TechChoice Swap(TechChoice current, ChoiceSwap swap, PoolSkillIndex pool)
    {
        string skillName = swap.SkillName.Trim();
        string skillKey = pool.KeyOf(skillName);
        int holders = pool.CountHolders(skillKey);

        return new TechChoice(
            current.Layer,
            swap.Technology.Trim(),
            skillName,
            skillKey,
            OriginTagPolicy.Derive(documentTechnology: null, holders, pool.Strategy),
            holders,
            OriginTagPolicy.IsPotentialGap(holders),
            UserRationale,
            Evidence: [],
            new ReplacedChoice(current.Technology, current.Origin, swap.MandatedSwapConfirmed))
        {
            Kind = current.Kind,
            Responsibility = current.Responsibility,
        };
    }

    private static bool IsBadName(string value) =>
        value.Trim().Length is 0 or > BlueprintVerifier.MaxNameLength;

    private static string Line(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
