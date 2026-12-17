using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.SolutionArchitect;

namespace PlanForge.Agents.Blueprint;

/// <summary>
/// Keeps only the user flows of a proposal that C# can verify, and numbers their steps. Flows are display-only, so a bad
/// flow or step is dropped silently: it never adds an error, costs a repair round or fails the run.
/// </summary>
/// <remarks>
/// A flow is kept when its name is <see cref="MinFlowNameLength"/> to <see cref="MaxFlowNameLength"/> characters and unique,
/// its actor is a kept person or external system named by a cited digest quote, and at least
/// <see cref="MinStepsPerFlow"/> steps survive, one of them touching the actor. A step is kept when both ends are known
/// elements, the label is 1 to <see cref="SystemContextVerifier.MaxLabelLength"/> characters and the kind parses; equal ends
/// make it a self step. Caps apply in proposal order. The model never sends numbers.
/// </remarks>
internal static class SequenceFlowVerifier
{
    /// <summary>The most flows kept.</summary>
    public const int MaxFlows = 8;

    /// <summary>The most steps kept per flow.</summary>
    public const int MaxStepsPerFlow = 16;

    /// <summary>The fewest steps a flow needs.</summary>
    public const int MinStepsPerFlow = 2;

    /// <summary>The shortest flow name.</summary>
    public const int MinFlowNameLength = 3;

    /// <summary>The longest flow name.</summary>
    public const int MaxFlowNameLength = 80;

    /// <summary>Filters the proposed flows against the kept context, the choices and the digest evidence.</summary>
    /// <param name="proposed">The flows the model proposed.</param>
    /// <param name="context">The kept people and external systems.</param>
    /// <param name="choices">The verified choices; their layers are the containers a step may touch.</param>
    /// <param name="digest">The digest whose evidence the cited passages are resolved against.</param>
    public static IReadOnlyList<SequenceFlow> Verify(
        IReadOnlyList<ProposedFlow> proposed, SystemContext context, IReadOnlyList<TechChoice> choices, RequirementsDigest digest)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(digest);

        DiagramElementResolver resolver = DiagramElementResolver.For(context, choices);
        Dictionary<int, Evidence> known = digest.Evidence.ToDictionary(item => item.Id.Value);
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        List<SequenceFlow> kept = [];

        foreach (ProposedFlow? flow in proposed)
        {
            if (kept.Count == MaxFlows)
            {
                break;
            }

            SequenceFlow? verified = VerifyFlow(flow, resolver, known, names);
            if (verified is not null)
            {
                kept.Add(verified);
            }
        }

        return kept;
    }

    /// <summary>
    /// Re-filters flows that were verified earlier against the choices and context that exist now, for example after a
    /// decision. There is no evidence check: the quotes were verified when the flow was made.
    /// </summary>
    public static IReadOnlyList<SequenceFlow> KeepConsistent(
        IReadOnlyList<SequenceFlow> flows, SystemContext context, IReadOnlyList<TechChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(flows);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(choices);

        DiagramElementResolver resolver = DiagramElementResolver.For(context, choices);
        List<SequenceFlow> kept = [];
        foreach (SequenceFlow flow in flows)
        {
            DiagramElementRef? actor = resolver.Resolve(flow.Actor.Kind, flow.Actor.Name);
            List<FlowStep> steps = [.. flow.Steps.Select(step => StillResolves(step, resolver)).OfType<FlowStep>()];
            if (actor is not null && HasEnoughSteps(actor, steps))
            {
                kept.Add(flow with { Actor = actor, Steps = Number(steps) });
            }
        }

        return kept;
    }

    private static SequenceFlow? VerifyFlow(
        ProposedFlow? flow, DiagramElementResolver resolver, Dictionary<int, Evidence> known, HashSet<string> names)
    {
        string name = flow?.Name?.Trim() ?? "";
        DiagramElementRef? actor = resolver.Resolve(flow?.ActorKind, flow?.Actor);
        if (flow is null || name.Length is < MinFlowNameLength or > MaxFlowNameLength || names.Contains(name) || actor is null or { Kind: DiagramElementKind.Container })
        {
            return null;
        }

        List<Evidence> evidence = SystemContextVerifier.ResolveEvidence(flow.EvidenceIds ?? [], known);
        if (!evidence.Any(passage => passage.Quote.Contains(actor.Name, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        List<FlowStep> steps = [.. (flow.Steps ?? []).Select(step => VerifyStep(step, resolver)).OfType<FlowStep>().Take(MaxStepsPerFlow)];
        if (!HasEnoughSteps(actor, steps))
        {
            return null;
        }

        names.Add(name);

        return new SequenceFlow(name, actor, Number(steps), evidence);
    }

    private static FlowStep? VerifyStep(ProposedFlowStep? step, DiagramElementResolver resolver)
    {
        string label = step?.Label?.Trim() ?? "";
        DiagramElementRef? from = resolver.Resolve(step?.FromKind, step?.From);
        DiagramElementRef? to = resolver.Resolve(step?.ToKind, step?.To);
        bool kindKnown = Enum.TryParse(step?.Kind?.Trim(), ignoreCase: true, out FlowStepKind kind) && Enum.IsDefined(kind);
        if (label.Length is 0 or > SystemContextVerifier.MaxLabelLength || from is null || to is null || !kindKnown)
        {
            return null;
        }

        return KeepKind(from, to, label, kind);
    }

    private static FlowStep? StillResolves(FlowStep step, DiagramElementResolver resolver)
    {
        DiagramElementRef? from = resolver.Resolve(step.From.Kind, step.From.Name);
        DiagramElementRef? to = resolver.Resolve(step.To.Kind, step.To.Name);

        return from is null || to is null ? null : KeepKind(from, to, step.Label, step.Kind);
    }

    // Equal ends are a self step whatever was proposed; a self step with two different ends is dropped.
    private static FlowStep? KeepKind(DiagramElementRef from, DiagramElementRef to, string label, FlowStepKind kind)
    {
        FlowStepKind resolved = from == to ? FlowStepKind.Self : kind;

        return resolved == FlowStepKind.Self && from != to ? null : new FlowStep(Number: 0, from, to, label, resolved);
    }

    private static bool HasEnoughSteps(DiagramElementRef actor, List<FlowStep> steps) =>
        steps.Count >= MinStepsPerFlow && steps.Any(step => step.From == actor || step.To == actor);

    private static List<FlowStep> Number(List<FlowStep> steps) =>
        [.. steps.Select((step, index) => step with { Number = index + 1 })];
}
