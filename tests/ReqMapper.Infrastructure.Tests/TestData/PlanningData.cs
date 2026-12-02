using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Tests.Persistence;

namespace ReqMapper.Infrastructure.Tests.TestData;

/// <summary>Builds and saves planning runs and the project and documents they need.</summary>
internal static class PlanningData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    public static RequirementsDigest Digest { get; } = new(
        [new Capability("Invoicing", "Customers receive invoices.", [new EvidenceId(1)])],
        [new TechEvidence("PostgreSQL", TechnologyStance.Mandated, "Use PostgreSQL.", [new EvidenceId(1)])],
        [new Evidence(new EvidenceId(1), "Use PostgreSQL.", new ReqMapper.Agents.Abstractions.Planning.SourceLocation(Guid.NewGuid(), "spec.md", "Data", 3, 4, 2, null))],
        5);

    public static TechBlueprint Blueprint { get; } = new(
    [
        new TechChoice("Database", "PostgreSQL", "PostgreSQL", "POSTGRESQL", OriginTag.Mandated, 2, false, "Mandated.", Digest.Evidence, null),
        new TechChoice("Backend", "Go", "Go", "GO", OriginTag.Recommended, 0, true, "Chosen.", [], new ReplacedChoice("ASP.NET Core", OriginTag.PoolAligned, false)),
    ]);

    /// <summary>A plan with one task that nobody can do, so it needs no pool.</summary>
    public static PlanProposal Proposal { get; } = new(
        Blueprint,
        [new PlanEpic("E1", "Invoicing", null)],
        [new PlanStory("S1.1", "E1", "Invoices", null)],
        [new PlanTask("T1", "S1.1", "Build invoices", "Backend", "Go", "GO", 3, 20m, [])],
        new AllocationResult([], [new UnassignedTask("T1", UnassignedReason.NoQualifiedMember)], [], []),
        new PoolAvailability([], []),
        new AllocationPolicy(0.8m, 4m, 400m),
        8);

    public static PlanningRun Run(UserId owner, ProjectId projectId, params DocumentId[] documentIds) =>
        Run(owner, projectId, 1, documentIds);

    public static PlanningRun Run(UserId owner, ProjectId projectId, int topologyVersion, params DocumentId[] documentIds) =>
        PlanningRun.Start(owner, projectId, documentIds.Length == 0 ? [DocumentId.New()] : documentIds, 3, topologyVersion, Now).Value;

    public static async Task<Project> SaveProjectAsync(PostgresDatabaseFixture database, UserId owner, CancellationToken cancellationToken)
    {
        Project project = IngestionData.Project(owner);
        await using ReqMapperDbContext context = database.CreateContext(owner);
        context.Projects.Add(project);
        await context.SaveChangesAsync(cancellationToken);
        return project;
    }

    public static async Task SaveAsync(PostgresDatabaseFixture database, UserId owner, PlanningRun run, CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = database.CreateContext(owner);
        context.PlanningRuns.Add(run);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Saves a document with <paramref name="chunkCount"/> chunks.</summary>
    public static async Task<RequirementsDocument> SaveDocumentAsync(
        PostgresDatabaseFixture database, UserId owner, ProjectId projectId, string fileName, int chunkCount, CancellationToken cancellationToken)
    {
        RequirementsDocument document = IngestionData.Document(owner, projectId, fileName);
        await using ReqMapperDbContext context = database.CreateContext(owner);
        context.RequirementsDocuments.Add(document);
        for (int index = 0; index < chunkCount; index++)
        {
            context.DocumentChunks.Add(IngestionData.Chunk(owner, document.Id, index));
        }

        await context.SaveChangesAsync(cancellationToken);
        return document;
    }
}
