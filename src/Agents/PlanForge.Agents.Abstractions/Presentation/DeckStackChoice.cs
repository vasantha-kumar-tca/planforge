namespace PlanForge.Agents.Abstractions.Presentation;

/// <summary>One technology choice of the blueprint.</summary>
/// <param name="Layer">The layer the choice is for, for example "Backend".</param>
/// <param name="Technology">The chosen technology.</param>
/// <param name="Origin">Where the choice came from, for example "Mandated" or "Proposed".</param>
/// <param name="PotentialGap">Whether nobody on the team has the skill.</param>
/// <param name="Rationale">Why the technology was chosen.</param>
/// <param name="Evidence">The quotes from the requirements that support the choice.</param>
public sealed record DeckStackChoice(
    string Layer, string Technology, string Origin, bool PotentialGap, string Rationale, IReadOnlyList<DeckEvidence> Evidence);
