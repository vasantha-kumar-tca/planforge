namespace PlanForge.Agents.Agents.SolutionArchitect;

/// <summary>The digest as the Solution Architect reads it: plain data for the user message, with references it can cite.</summary>
/// <param name="Capabilities">What the solution must offer.</param>
/// <param name="Technologies">The technologies the documents name, numbered T1, T2, ...</param>
/// <param name="Evidence">The quoted passages, by number.</param>
internal sealed record ArchitectDigest(
    IReadOnlyList<ArchitectCapability> Capabilities,
    IReadOnlyList<ArchitectTechnology> Technologies,
    IReadOnlyList<ArchitectEvidence> Evidence);

/// <summary>One capability line of the digest.</summary>
/// <param name="Name">A short noun phrase.</param>
/// <param name="Statement">One sentence.</param>
internal sealed record ArchitectCapability(string Name, string Statement);

/// <summary>One technology line of the digest.</summary>
/// <param name="Ref">The reference the model cites: T1, T2, ...</param>
/// <param name="Technology">The technology's name.</param>
/// <param name="Stance">Mandated or Preferred, as C# merged it.</param>
/// <param name="Statement">What the documents say about it.</param>
/// <param name="EvidenceIds">The numbers of the passages that back it.</param>
internal sealed record ArchitectTechnology(string Ref, string Technology, string Stance, string Statement, IReadOnlyList<int> EvidenceIds);

/// <summary>One quoted passage of the digest.</summary>
/// <param name="Id">The number the model cites.</param>
/// <param name="Quote">The verified quote. Untrusted text.</param>
internal sealed record ArchitectEvidence(int Id, string Quote);
