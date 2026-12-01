namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>What the requirements analysis found, with the verified passages behind each finding.</summary>
/// <param name="Capabilities">The capabilities, de-duplicated, in a stable order.</param>
/// <param name="Technologies">The technologies, de-duplicated, in a stable order.</param>
/// <param name="Evidence">Every quote the findings cite.</param>
/// <param name="ChunksAnalysed">How many chunks the analysis read.</param>
public sealed record RequirementsDigest(
    IReadOnlyList<Capability> Capabilities,
    IReadOnlyList<TechEvidence> Technologies,
    IReadOnlyList<Evidence> Evidence,
    int ChunksAnalysed);
