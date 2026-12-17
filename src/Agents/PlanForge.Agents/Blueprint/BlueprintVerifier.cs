using System.Globalization;
using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.SolutionArchitect;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Blueprint;

/// <summary>
/// Re-checks the Solution Architect's proposal against the digest and the pool, and builds the blueprint. The model
/// only proposes: origin, pool holder count, potential gap and evidence are set here from the digest and the pool.
/// </summary>
/// <remarks>
/// A proposal is rejected, with every reason listed so one repair round can fix them all, when it has no choice or
/// more than <see cref="MaxChoices"/>, an empty or repeated layer, an empty technology, an empty or too long skill
/// name, a skill name that joins two or more pool skills, a reference to a technology that does not exist, a cited
/// passage that is not in the digest, or no choice for a technology the documents mandate.
/// </remarks>
internal static class BlueprintVerifier
{
    /// <summary>The most choices a blueprint may have.</summary>
    public const int MaxChoices = 12;

    /// <summary>The longest skill name or technology name accepted.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Verifies a proposal and builds the blueprint, or lists every reason it was rejected.</summary>
    /// <param name="proposal">What the Solution Architect proposed.</param>
    /// <param name="digest">The requirements digest the evidence is checked against.</param>
    /// <param name="pool">The pool skill index the skill names are checked against.</param>
    /// <param name="maxReferencesPerChoice">The most cited pages one choice keeps; from <c>ExternalToolLimitsOptions.MaxReferencesPerChoice</c>.</param>
    /// <param name="externalCalls">The external tool calls of the step that wrote <paramref name="proposal"/>; a cited page is kept only if one of them returned it. <see langword="null"/> for none.</param>
    /// <param name="usage">What the external tools did while the proposal was made; set on the blueprint. <see langword="null"/> for none.</param>
    public static BlueprintVerification Verify(
        BlueprintProposal proposal, RequirementsDigest digest, PoolSkillIndex pool, int maxReferencesPerChoice, IReadOnlyList<ExternalToolCallRecord>? externalCalls = null,
        ExternalToolUsage? usage = null)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(digest);
        ArgumentNullException.ThrowIfNull(pool);

        List<string> errors = [];
        List<TechChoice> choices = [];
        externalCalls ??= [];

        CheckCount(proposal, errors);
        HashSet<string> layers = new(StringComparer.OrdinalIgnoreCase);
        foreach ((ProposedChoice proposed, int position) in proposal.Choices.Select((choice, index) => (choice, index + 1)))
        {
            if (proposed is null)
            {
                errors.Add(Line($"Choice {position} is missing."));
                continue;
            }

            TechChoice? choice = VerifyChoice(proposed, position, digest, pool, layers, externalCalls, maxReferencesPerChoice, errors);
            if (choice is not null)
            {
                choices.Add(choice);
            }
        }

        CheckMandatedAreChosen(proposal, digest, errors);

        return errors.Count > 0
            ? new BlueprintVerification(Blueprint: null, errors)
            : new BlueprintVerification(new TechBlueprint(choices) { ExternalTools = usage, Context = VerifyContext(proposal, choices, digest) }, []);
    }

    private static SystemContext VerifyContext(BlueprintProposal proposal, List<TechChoice> choices, RequirementsDigest digest)
    {
        SystemContext context = SystemContextVerifier.Verify(proposal, choices, digest);

        return context with { Flows = SequenceFlowVerifier.Verify(proposal.Flows, context, choices, digest) };
    }

    private static void CheckCount(BlueprintProposal proposal, List<string> errors)
    {
        if (proposal.Choices.Count == 0 || proposal.Choices.Count > MaxChoices)
        {
            errors.Add(Line($"The blueprint has {proposal.Choices.Count} choices; it must have between 1 and {MaxChoices}."));
        }
    }

    private static TechChoice? VerifyChoice(
        ProposedChoice proposed,
        int position,
        RequirementsDigest digest,
        PoolSkillIndex pool,
        HashSet<string> layers,
        IReadOnlyList<ExternalToolCallRecord> externalCalls,
        int maxReferencesPerChoice,
        List<string> errors)
    {
        int before = errors.Count;
        string layer = proposed.Layer.Trim();
        string technology = proposed.Technology.Trim();
        string skillName = proposed.SkillName.Trim();

        CheckLayer(layer, position, layers, errors);
        CheckName(technology, "technology", position, errors);
        CheckName(skillName, "skill name", position, errors);

        string skillKey = pool.KeyOf(skillName);
        IReadOnlyList<PoolSkillName> joined = pool.JoinedPoolSkills(skillKey);
        if (skillName.Length > 0 && joined.Count > 1)
        {
            string names = string.Join(", ", joined.Select(skill => $"'{skill.DisplayName}'"));
            errors.Add(Line(
                $"Choice {position} names the skill '{skillName}', which joins the pool skills {names}. Name one skill, not several."));
        }

        TechEvidence? referenced = ResolveReference(proposed.TechnologyRef, position, digest, errors);
        List<Evidence>? evidence = ResolveEvidence(proposed, referenced, position, digest, errors);

        if (errors.Count > before || evidence is null)
        {
            return null;
        }

        int holders = pool.CountHolders(skillKey);

        return new TechChoice(
            layer,
            technology,
            skillName,
            skillKey,
            OriginTagPolicy.Derive(referenced, holders, pool.Strategy),
            holders,
            OriginTagPolicy.IsPotentialGap(holders),
            proposed.Rationale.Trim(),
            evidence,
            Replaces: null)
        {
            ExternalReferences = ExternalReferenceVerifier.Verify(proposed.ExternalReferences, externalCalls, maxReferencesPerChoice),
            Kind = KindOf(proposed.ContainerKind),
            Responsibility = ResponsibilityOf(proposed.Responsibility),
        };
    }

    private static ContainerKind KindOf(string? text) =>
        Enum.TryParse(text?.Trim(), ignoreCase: true, out ContainerKind kind) && Enum.IsDefined(kind) ? kind : ContainerKind.Other;

    private static string ResponsibilityOf(string? text)
    {
        string trimmed = text?.Trim() ?? "";

        return trimmed.Length > SystemContextVerifier.MaxDescriptionLength ? "" : trimmed;
    }

    private static void CheckLayer(string layer, int position, HashSet<string> layers, List<string> errors)
    {
        if (layer.Length == 0)
        {
            errors.Add(Line($"Choice {position} has an empty layer."));
        }
        else if (!layers.Add(layer))
        {
            errors.Add(Line($"Choice {position} repeats the layer '{layer}'; each layer may appear once."));
        }
    }

    private static void CheckName(string value, string what, int position, List<string> errors)
    {
        if (value.Length == 0 || value.Length > MaxNameLength)
        {
            errors.Add(Line($"Choice {position} has a {what} that is empty or longer than {MaxNameLength} characters."));
        }
    }

    private static TechEvidence? ResolveReference(string? reference, int position, RequirementsDigest digest, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return null;
        }

        TechEvidence? technology = TechnologyRefs.Resolve(reference, digest);
        if (technology is null)
        {
            errors.Add(Line($"Choice {position} points at the technology reference '{reference.Trim()}', which is not in the list."));
        }

        return technology;
    }

    private static List<Evidence>? ResolveEvidence(
        ProposedChoice proposed, TechEvidence? referenced, int position, RequirementsDigest digest, List<string> errors)
    {
        Dictionary<int, Evidence> known = digest.Evidence.ToDictionary(item => item.Id.Value);
        IEnumerable<int> ids = (referenced?.EvidenceIds.Select(id => id.Value) ?? []).Concat(proposed.EvidenceIds).Distinct();
        List<Evidence> evidence = [];
        bool valid = true;

        foreach (int id in ids)
        {
            if (known.TryGetValue(id, out Evidence? item))
            {
                evidence.Add(item);
                continue;
            }

            valid = false;
            errors.Add(Line($"Choice {position} cites passage {id}, which is not in the list."));
        }

        return valid ? evidence : null;
    }

    private static void CheckMandatedAreChosen(BlueprintProposal proposal, RequirementsDigest digest, List<string> errors)
    {
        for (int index = 0; index < digest.Technologies.Count; index++)
        {
            TechEvidence technology = digest.Technologies[index];
            if (technology.Stance != TechnologyStance.Mandated)
            {
                continue;
            }

            string reference = TechnologyRefs.For(index);
            bool chosen = proposal.Choices.Any(choice =>
                choice is { TechnologyRef: { } pointer } && string.Equals(pointer.Trim(), reference, StringComparison.OrdinalIgnoreCase));
            if (!chosen)
            {
                errors.Add(Line($"The technology {reference} is mandated but no choice uses it."));
            }
        }
    }

    private static string Line(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
