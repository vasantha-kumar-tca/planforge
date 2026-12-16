using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Agents;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Tests.Persistence;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Agents;

public sealed class EfRequirementsDocumentSourceTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task Chunks_are_read_in_snapshot_order_across_documents()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        RequirementsDocument first = await PlanningData.SaveDocumentAsync(database, _owner, project.Id, "first.md", 2, ct);
        RequirementsDocument second = await PlanningData.SaveDocumentAsync(database, _owner, project.Id, "second.md", 3, ct);
        ProjectRef snapshot = Snapshot(project, second, first);

        List<RequirementsChunk> all = await ReadAsync(_owner, snapshot, ChunkPosition.Start, 100, ct);

        all.Select(chunk => chunk.Position).ShouldBe(
        [
            new ChunkPosition(0, 0), new ChunkPosition(0, 1), new ChunkPosition(0, 2),
            new ChunkPosition(1, 0), new ChunkPosition(1, 1),
        ]);
        all.Select(chunk => chunk.Location.DocumentName).Distinct().ShouldBe(["second.md", "first.md"]);
    }

    [Fact]
    public async Task A_page_continues_after_the_given_position_and_stops_at_the_page_size()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        RequirementsDocument first = await PlanningData.SaveDocumentAsync(database, _owner, project.Id, "first.md", 2, ct);
        RequirementsDocument second = await PlanningData.SaveDocumentAsync(database, _owner, project.Id, "second.md", 3, ct);
        ProjectRef snapshot = Snapshot(project, first, second);

        List<RequirementsChunk> page = await ReadAsync(_owner, snapshot, new ChunkPosition(0, 0), 2, ct);

        page.Select(chunk => chunk.Position).ShouldBe([new ChunkPosition(0, 1), new ChunkPosition(1, 0)]);
    }

    [Fact]
    public async Task Reading_after_the_last_chunk_returns_nothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        RequirementsDocument only = await PlanningData.SaveDocumentAsync(database, _owner, project.Id, "only.md", 2, ct);

        List<RequirementsChunk> page = await ReadAsync(_owner, Snapshot(project, only), new ChunkPosition(0, 1), 10, ct);

        page.ShouldBeEmpty();
    }

    [Fact]
    public async Task Only_documents_in_the_snapshot_are_read_and_counted()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        RequirementsDocument included = await PlanningData.SaveDocumentAsync(database, _owner, project.Id, "included.md", 2, ct);
        await PlanningData.SaveDocumentAsync(database, _owner, project.Id, "uploaded-later.md", 4, ct);
        ProjectRef snapshot = Snapshot(project, included);

        List<RequirementsChunk> chunks = await ReadAsync(_owner, snapshot, ChunkPosition.Start, 100, ct);
        int count = await SourceFor(_owner).CountChunksAsync(snapshot, ct);

        chunks.Count.ShouldBe(2);
        count.ShouldBe(2);
    }

    [Fact]
    public async Task Another_owner_sees_no_chunks()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        RequirementsDocument document = await PlanningData.SaveDocumentAsync(database, _owner, project.Id, "private.md", 2, ct);
        ProjectRef snapshot = Snapshot(project, document);
        UserId stranger = TestOwners.Fresh();

        List<RequirementsChunk> chunks = await ReadAsync(stranger, snapshot, ChunkPosition.Start, 100, ct);
        int count = await SourceFor(stranger).CountChunksAsync(snapshot, ct);

        chunks.ShouldBeEmpty();
        count.ShouldBe(0);
    }

    [Fact]
    public async Task A_chunk_merging_pages_one_two_and_three_is_read_with_each_section_start_and_its_own_page()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        RequirementsDocument document = IngestionData.Document(_owner, project.Id, "pages.pdf");
        ChunkSection[] sections =
        [
            new(0, new PlanForge.Domain.Documents.SourceLocation("Scope", 1, 1, pageNumber: 1)),
            new(15, new PlanForge.Domain.Documents.SourceLocation(null, 1, 1, pageNumber: 2)),
            new(30, new PlanForge.Domain.Documents.SourceLocation(null, 1, 1, pageNumber: 3)),
        ];
        await using (PlanForgeDbContext context = database.CreateContext(_owner))
        {
            context.RequirementsDocuments.Add(document);
            context.DocumentChunks.Add(DocumentChunk.Create(
                document.Id, 0, _owner, "Page one text.\nPage two text.\nPage three text.", sections[0].Location, sections));
            await context.SaveChangesAsync(ct);
        }

        RequirementsChunk chunk = (await ReadAsync(_owner, Snapshot(project, document), ChunkPosition.Start, 10, ct)).ShouldHaveSingleItem();

        chunk.Sections.Select(section => section.CharacterOffset).ShouldBe([0, 15, 30]);
        chunk.Sections.Select(section => section.Location.PageNumber).ShouldBe([1, 2, 3]);
        chunk.Sections.ShouldAllBe(section => section.Location.DocumentName == "pages.pdf" && section.Location.DocumentId == document.Id.Value);
        chunk.Location.PageNumber.ShouldBe(1);
    }

    [Fact]
    public async Task A_chunk_stored_without_sections_is_read_with_an_empty_section_list()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        RequirementsDocument document = await PlanningData.SaveDocumentAsync(database, _owner, project.Id, "old.md", 1, ct);

        RequirementsChunk chunk = (await ReadAsync(_owner, Snapshot(project, document), ChunkPosition.Start, 10, ct)).ShouldHaveSingleItem();

        chunk.Sections.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_page_size_below_one_is_rejected()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var snapshot = new ProjectRef(Guid.NewGuid(), []);

        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => ReadAsync(_owner, snapshot, ChunkPosition.Start, 0, ct));
    }

    private async Task<List<RequirementsChunk>> ReadAsync(
        UserId owner, ProjectRef snapshot, ChunkPosition after, int maxCount, CancellationToken ct)
    {
        var chunks = new List<RequirementsChunk>();
        await foreach (RequirementsChunk chunk in SourceFor(owner).ReadChunksAsync(snapshot, after, maxCount, ct))
        {
            chunks.Add(chunk);
        }

        return chunks;
    }

    private EfRequirementsDocumentSource SourceFor(UserId owner) =>
        new(new OwnerContextFactory(database.ConnectionString, owner));

    private static ProjectRef Snapshot(Project project, params RequirementsDocument[] documents) =>
        new(project.Id.Value, [.. documents.Select(document => document.Id.Value)]);
}
