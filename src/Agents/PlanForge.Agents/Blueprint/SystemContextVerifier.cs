using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.SolutionArchitect;

namespace PlanForge.Agents.Blueprint;

/// <summary>
/// Keeps only the people, external systems and arrows of a proposal that C# can verify, and drops the rest. The
/// context is display-only, so a bad item never adds an error: it never costs a repair round or fails the run.
/// </summary>
/// <remarks>
/// A person or external system is kept when its name is <see cref="MinNameLength"/> to <see cref="MaxNameLength"/> characters, is unique among
/// people, external systems and layers, and a cited digest passage contains the name. An arrow is kept when both ends
/// are kept elements or layers, it is no self-loop or duplicate, and its label is 1 to <see cref="MaxLabelLength"/>
/// characters. Anything beyond a cap is dropped in proposal order.
/// </remarks>
internal static class SystemContextVerifier
{
    /// <summary>The most people kept.</summary>
    public const int MaxPeople = 6;

    /// <summary>The most external systems kept.</summary>
    public const int MaxExternalSystems = 8;

    /// <summary>The most arrows kept.</summary>
    public const int MaxRelationships = 24;

    /// <summary>The shortest name of a person or external system; a shorter one would match almost any quote.</summary>
    public const int MinNameLength = 3;

    /// <summary>The longest name of a person or external system.</summary>
    public const int MaxNameLength = 60;

    /// <summary>The longest description of a person or external system, and the longest responsibility of a container.</summary>
    public const int MaxDescriptionLength = 120;

    /// <summary>The longest arrow label.</summary>
    public const int MaxLabelLength = 60;

    /// <summary>Filters a proposal's context against the verified choices and the digest evidence.</summary>
    /// <param name="proposal">What the Solution Architect proposed.</param>
    /// <param name="choices">The verified choices; their layers are the containers an arrow may touch.</param>
    /// <param name="digest">The digest whose evidence the cited passages are resolved against.</param>
    public static SystemContext Verify(BlueprintProposal proposal, IReadOnlyList<TechChoice> choices, RequirementsDigest digest)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(digest);

        Dictionary<int, Evidence> known = digest.Evidence.ToDictionary(item => item.Id.Value);
        HashSet<string> usedNames = new(choices.Select(choice => choice.Layer), StringComparer.OrdinalIgnoreCase);

        List<ContextPerson> people = [.. KeepItems(proposal.People, known, usedNames, MaxPeople)
            .Select(item => new ContextPerson(item.Name, item.Description, item.Evidence))];
        List<ExternalSystem> externals = [.. KeepItems(proposal.ExternalSystems, known, usedNames, MaxExternalSystems)
            .Select(item => new ExternalSystem(item.Name, item.Description, item.Evidence))];

        DiagramElementResolver resolver = new(
            people.Select(person => person.Name), choices.Select(choice => choice.Layer), externals.Select(external => external.Name));

        return new SystemContext(people, externals, KeepRelationships(proposal.Relationships, resolver));
    }

    private static List<KeptItem> KeepItems(
        IReadOnlyList<ProposedContextItem> proposed, Dictionary<int, Evidence> known, HashSet<string> usedNames, int cap)
    {
        List<KeptItem> kept = [];
        foreach (ProposedContextItem? item in proposed)
        {
            if (kept.Count == cap)
            {
                break;
            }

            string name = item?.Name?.Trim() ?? "";
            if (item is null || name.Length is < MinNameLength or > MaxNameLength || usedNames.Contains(name))
            {
                continue;
            }

            List<Evidence> evidence = ResolveEvidence(item.EvidenceIds, known);
            if (!evidence.Any(passage => passage.Quote.Contains(name, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            usedNames.Add(name);
            kept.Add(new KeptItem(name, Truncate(item.Description), evidence));
        }

        return kept;
    }

    internal static List<Evidence> ResolveEvidence(IReadOnlyList<int> ids, Dictionary<int, Evidence> known) =>
        [.. ids.Distinct().Where(known.ContainsKey).Select(id => known[id])];

    private static List<Relationship> KeepRelationships(
        IReadOnlyList<ProposedRelationship> proposed, DiagramElementResolver resolver)
    {
        List<Relationship> kept = [];
        HashSet<(DiagramElementRef, DiagramElementRef)> seen = [];
        foreach (ProposedRelationship? item in proposed)
        {
            if (kept.Count == MaxRelationships)
            {
                break;
            }

            string label = item?.Label?.Trim() ?? "";
            DiagramElementRef? from = resolver.Resolve(item?.FromKind, item?.From);
            DiagramElementRef? to = resolver.Resolve(item?.ToKind, item?.To);
            if (label.Length is 0 or > MaxLabelLength || from is null || to is null || from == to || !seen.Add((from, to)))
            {
                continue;
            }

            kept.Add(new Relationship(from, to, label));
        }

        return kept;
    }

    private static string Truncate(string? description)
    {
        string trimmed = description?.Trim() ?? "";

        return trimmed.Length > MaxDescriptionLength ? trimmed[..MaxDescriptionLength] : trimmed;
    }

    private sealed record KeptItem(string Name, string Description, IReadOnlyList<Evidence> Evidence);
}
