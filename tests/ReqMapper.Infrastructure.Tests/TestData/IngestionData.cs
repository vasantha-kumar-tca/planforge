using Microsoft.Extensions.Hosting;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Infrastructure.Tests.TestData;

/// <summary>Builds valid projects, documents and chunks through the domain factories.</summary>
internal static class IngestionData
{
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    public static Project Project(UserId owner, string name = "Billing rewrite", int durationWeeks = 12) =>
        ReqMapper.Domain.Projects.Project.Create(owner, ProjectDetails.Create(name, durationWeeks).Value, _now);

    public static RequirementsDocument Document(
        UserId owner, ProjectId projectId, string fileName = "spec.md", DateTimeOffset? createdAt = null) =>
        RequirementsDocument.Create(
            DocumentId.New(),
            owner,
            projectId,
            DisplayFileName.Create(fileName),
            DocumentSource.Uploaded,
            1_024,
            createdAt ?? _now);

    public static DocumentChunk Chunk(UserId owner, DocumentId documentId, int index, string? headingPath = "Billing > Invoices") =>
        DocumentChunk.Create(documentId, index, owner, $"Chunk {index} text.", new SourceLocation(headingPath, index + 1, index + 2));

    public static IHostEnvironment HostAt(string contentRootPath)
    {
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.ContentRootPath.Returns(contentRootPath);
        return environment;
    }
}
