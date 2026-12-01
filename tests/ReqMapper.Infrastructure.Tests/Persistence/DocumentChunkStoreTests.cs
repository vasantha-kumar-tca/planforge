using Microsoft.EntityFrameworkCore;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Persistence;

public sealed class DocumentChunkStoreTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task Added_chunks_are_stored_with_their_location()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await SaveDocument(_owner, ct);
        var location = new SourceLocation("Billing > Invoices", 10, 14, pageNumber: 2, slideNumber: 3);

        await AddChunks(_owner, [DocumentChunk.Create(document.Id, 0, _owner, "Invoices are monthly.", location)], ct);

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        DocumentChunk stored = await reading.DocumentChunks.AsNoTracking().SingleAsync(ct);
        stored.Text.ShouldBe("Invoices are monthly.");
        stored.Location.ShouldBe(location);
        stored.Index.ShouldBe(0);
    }

    [Fact]
    public async Task A_chunk_that_merges_pages_one_two_and_three_keeps_each_section_offset_and_location()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await SaveDocument(_owner, ct);
        ChunkSection[] sections =
        [
            new(0, new SourceLocation("Scope", 1, 1, pageNumber: 1)),
            new(15, new SourceLocation(null, 1, 2, pageNumber: 2)),
            new(30, new SourceLocation("Hosting > Cloud", 1, 1, pageNumber: 3)),
        ];
        DocumentChunk chunk = DocumentChunk.Create(
            document.Id, 0, _owner, "Page one text.\nPage two text.\nPage three text.", sections[0].Location, sections);

        await AddChunks(_owner, [chunk], ct);

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        DocumentChunk stored = await reading.DocumentChunks.AsNoTracking().SingleAsync(ct);
        stored.Sections.ShouldBe(sections);
    }

    [Fact]
    public async Task A_chunk_saved_without_sections_reads_back_with_an_empty_list()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await SaveDocument(_owner, ct);

        await AddChunks(_owner, [IngestionData.Chunk(_owner, document.Id, 0)], ct);

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        DocumentChunk stored = await reading.DocumentChunks.AsNoTracking().SingleAsync(ct);
        stored.Sections.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_chunk_without_heading_or_page_is_stored_with_empty_values()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await SaveDocument(_owner, ct);

        await AddChunks(_owner, [IngestionData.Chunk(_owner, document.Id, 0, headingPath: null)], ct);

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        DocumentChunk stored = await reading.DocumentChunks.AsNoTracking().SingleAsync(ct);
        stored.Location.HeadingPath.ShouldBeNull();
        stored.Location.PageNumber.ShouldBeNull();
        stored.Location.SlideNumber.ShouldBeNull();
    }

    [Fact]
    public async Task A_heading_path_of_the_maximum_length_fits_the_column()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await SaveDocument(_owner, ct);
        string longest = new('h', SourceLocation.MaxHeadingPathLength);

        await AddChunks(_owner, [IngestionData.Chunk(_owner, document.Id, 0, longest)], ct);

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        DocumentChunk stored = await reading.DocumentChunks.AsNoTracking().SingleAsync(ct);
        stored.Location.HeadingPath.ShouldBe(longest);
    }

    [Fact]
    public async Task A_batch_is_saved_and_leaves_nothing_tracked()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await SaveDocument(_owner, ct);
        DocumentChunk[] batch = [.. Enumerable.Range(0, 50).Select(index => IngestionData.Chunk(_owner, document.Id, index))];

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        await new DocumentChunkStore(context).AddRangeAsync(batch, ct);

        context.ChangeTracker.Entries().ShouldBeEmpty();
        (await context.DocumentChunks.CountAsync(ct)).ShouldBe(50);
    }

    [Fact]
    public async Task Delete_for_document_removes_only_that_documents_chunks()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument target = await SaveDocument(_owner, ct);
        RequirementsDocument other = await SaveDocument(_owner, ct);
        await AddChunks(_owner, [IngestionData.Chunk(_owner, target.Id, 0), IngestionData.Chunk(_owner, target.Id, 1), IngestionData.Chunk(_owner, other.Id, 0)], ct);

        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            await new DocumentChunkStore(context).DeleteForDocumentAsync(target.Id, ct);
        }

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        (await reading.DocumentChunks.Select(chunk => chunk.DocumentId).ToListAsync(ct)).ShouldBe([other.Id]);
    }

    [Fact]
    public async Task Deleting_the_chunks_of_a_document_without_chunks_is_fine()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await SaveDocument(_owner, ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        await new DocumentChunkStore(context).DeleteForDocumentAsync(document.Id, ct);

        (await context.DocumentChunks.CountAsync(ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Another_owner_cannot_see_or_delete_the_chunks()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        RequirementsDocument document = await SaveDocument(_owner, ct);
        await AddChunks(_owner, [IngestionData.Chunk(_owner, document.Id, 0)], ct);

        await using (ReqMapperDbContext strangerContext = database.CreateContext(TestOwners.Fresh()))
        {
            (await strangerContext.DocumentChunks.CountAsync(ct)).ShouldBe(0);
            await new DocumentChunkStore(strangerContext).DeleteForDocumentAsync(document.Id, ct);
        }

        await using ReqMapperDbContext ownerContext = database.CreateContext(_owner);
        (await ownerContext.DocumentChunks.CountAsync(ct)).ShouldBe(1);
    }

    private async Task<RequirementsDocument> SaveDocument(UserId owner, CancellationToken ct)
    {
        Project project = IngestionData.Project(owner);
        RequirementsDocument document = IngestionData.Document(owner, project.Id);
        await using ReqMapperDbContext context = database.CreateContext(owner);
        context.Projects.Add(project);
        context.RequirementsDocuments.Add(document);
        await context.SaveChangesAsync(ct);
        return document;
    }

    private async Task AddChunks(UserId owner, IReadOnlyList<DocumentChunk> chunks, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(owner);
        await new DocumentChunkStore(context).AddRangeAsync(chunks, ct);
    }
}
