using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Projects;

namespace PlanForge.Domain.Tests.TestData;

/// <summary>Builds documents in any status by walking the real status machine, so a test states only what it is about.</summary>
internal static class DocumentBuilder
{
    public static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset Later = Now.AddMinutes(5);

    public static readonly UserId Owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));

    public static readonly ProjectId Project = new(Guid.Parse("3d6c1f0a-7b52-4c1e-8a4f-0e9d5b2a7c13"));

    public static RequirementsDocument Queued() =>
        RequirementsDocument.Create(
            DocumentId.New(), Owner, Project, DisplayFileName.Create("spec.md"), DocumentSource.Uploaded, 1_024, Now);

    /// <summary>A document that has reached <paramref name="status"/> through the allowed transitions.</summary>
    public static RequirementsDocument In(DocumentStatus status)
    {
        RequirementsDocument document = Queued();
        if (status == DocumentStatus.Queued)
        {
            return document;
        }

        if (status == DocumentStatus.Failed)
        {
            document.Fail(DocumentErrors.ProcessingError, Now);
            return document;
        }

        document.BeginChecking(Now);
        if (status >= DocumentStatus.Extracting)
        {
            document.BeginExtracting(DocumentFormat.Markdown, Now);
        }

        if (status >= DocumentStatus.Chunking)
        {
            document.BeginChunking(Now);
        }

        if (status == DocumentStatus.Ready)
        {
            document.Complete(3, Now);
        }

        return document;
    }
}
