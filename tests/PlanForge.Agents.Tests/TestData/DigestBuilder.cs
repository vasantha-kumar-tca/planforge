using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Tests.TestData;

/// <summary>A small requirements digest for the Solution Architect tests: T1 is mandated, T2 is preferred.</summary>
internal static class DigestBuilder
{
    public const string MandatedQuote = "The system must be hosted on Azure App Service.";
    public const string PreferredQuote = "The team would like React for the frontend.";

    private static readonly Guid _documentId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static RequirementsDigest Sample { get; } = new(
        [new Capability("Hosting", "Runs in the cloud.", [new EvidenceId(1)])],
        [
            new TechEvidence("Azure App Service", TechnologyStance.Mandated, "Hosting is mandated.", [new EvidenceId(1)]),
            new TechEvidence("React", TechnologyStance.Preferred, "Frontend is preferred.", [new EvidenceId(2)]),
        ],
        [Evidence(1, MandatedQuote, page: 2), Evidence(2, PreferredQuote, page: 3)],
        ChunksAnalysed: 2);

    /// <summary>A digest with one quote and no technology at all.</summary>
    public static RequirementsDigest WithQuote(string quote) =>
        new([], [], [Evidence(1, quote, page: 1)], ChunksAnalysed: 1);

    /// <summary>A digest that states the given number of capabilities and names no technology.</summary>
    public static RequirementsDigest WithCapabilities(int count) =>
        new(
            [.. Enumerable.Range(1, count).Select(number => new Capability($"Capability {number}", "Does something.", [new EvidenceId(1)]))],
            [],
            [Evidence(1, "The system must do several things.", page: 1)],
            ChunksAnalysed: 1);

    private static Evidence Evidence(int id, string quote, int page) =>
        new(new EvidenceId(id), quote, new SourceLocation(_documentId, "spec.pdf", null, 1, 1, page, null));
}
