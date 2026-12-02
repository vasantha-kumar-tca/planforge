using Microsoft.EntityFrameworkCore;
using ReqMapper.Application.Contracts.Models.Projects;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Persistence;

public sealed class ProjectRepositoryTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_saved_project_is_read_back()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = IngestionData.Project(_owner, "Billing rewrite", 12);
        await Save(project, ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        Project? loaded = await new ProjectRepository(context).FindAsync(project.Id, ct);

        loaded.ShouldNotBeNull();
        loaded.Name.ShouldBe("Billing rewrite");
        loaded.DurationWeeks.ShouldBe(12);
        loaded.OwnerId.ShouldBe(_owner);
    }

    [Fact]
    public async Task List_returns_each_project_with_its_document_count_and_not_another_owners()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project withTwo = IngestionData.Project(_owner, "Two documents");
        Project withNone = IngestionData.Project(_owner, "No documents");
        await Save(withTwo, ct);
        await Save(withNone, ct);
        await SaveDocuments(withTwo, ct);
        await Save(IngestionData.Project(TestOwners.Fresh(), "Someone else's"), ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        IReadOnlyList<ProjectListing> listings = await new ProjectRepository(context).ListAsync(ct);

        listings.OrderBy(listing => listing.Project.Name, StringComparer.Ordinal)
            .Select(listing => (listing.Project.Name, listing.DocumentCount))
            .ShouldBe([("No documents", 0), ("Two documents", 2)]);
    }

    [Fact]
    public async Task Find_does_not_return_another_owners_project()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = IngestionData.Project(_owner);
        await Save(project, ct);

        await using ReqMapperDbContext strangerContext = database.CreateContext(TestOwners.Fresh());
        Project? found = await new ProjectRepository(strangerContext).FindAsync(project.Id, ct);

        found.ShouldBeNull();
    }

    [Fact]
    public async Task An_update_is_saved()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = IngestionData.Project(_owner);
        await Save(project, ct);

        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            var repository = new ProjectRepository(context);
            Project tracked = (await repository.FindAsync(project.Id, ct)).ShouldNotBeNull();
            tracked.Update(ProjectDetails.Create("Renamed", 20).Value, DateTimeOffset.UnixEpoch);
            await repository.SaveChangesAsync(ct);
        }

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        Project reloaded = (await new ProjectRepository(reading).FindAsync(project.Id, ct)).ShouldNotBeNull();
        reloaded.Name.ShouldBe("Renamed");
        reloaded.DurationWeeks.ShouldBe(20);
    }

    [Fact]
    public async Task Removing_a_project_removes_its_documents_and_their_chunks()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = IngestionData.Project(_owner);
        await Save(project, ct);
        var document = IngestionData.Document(_owner, project.Id);
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            context.RequirementsDocuments.Add(document);
            context.DocumentChunks.Add(IngestionData.Chunk(_owner, document.Id, 0));
            await context.SaveChangesAsync(ct);
        }

        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            var repository = new ProjectRepository(context);
            repository.Remove((await repository.FindAsync(project.Id, ct)).ShouldNotBeNull());
            await repository.SaveChangesAsync(ct);
        }

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        (await reading.Projects.CountAsync(ct)).ShouldBe(0);
        (await reading.RequirementsDocuments.CountAsync(ct)).ShouldBe(0);
        (await reading.DocumentChunks.CountAsync(ct)).ShouldBe(0);
    }

    private async Task Save(Project project, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = new ProjectRepository(context);
        repository.Add(project);
        await repository.SaveChangesAsync(ct);
    }

    private async Task SaveDocuments(Project project, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        context.RequirementsDocuments.Add(IngestionData.Document(_owner, project.Id, "a.md"));
        context.RequirementsDocuments.Add(IngestionData.Document(_owner, project.Id, "b.md"));
        await context.SaveChangesAsync(ct);
    }
}
