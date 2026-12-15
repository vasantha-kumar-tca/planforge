using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>Builds documents in any status by walking the real status machine.</summary>
internal static class DocumentBuilder
{
    public static RequirementsDocument In(
        ProjectId projectId, DocumentStatus status, string fileName = "spec.md", DateTimeOffset? createdAt = null,
        DocumentSource source = DocumentSource.Uploaded)
    {
        DateTimeOffset now = createdAt ?? ProjectBuilder.Now;
        RequirementsDocument document = RequirementsDocument.Create(
            DocumentId.New(),
            ProjectBuilder.Owner,
            projectId,
            source == DocumentSource.Pasted ? DisplayFileName.Pasted : DisplayFileName.Create(fileName),
            source,
            1_024,
            now);

        if (status == DocumentStatus.Failed)
        {
            document.Fail(DocumentErrors.ProcessingError, now);
            return document;
        }

        if (status >= DocumentStatus.Checking)
        {
            document.BeginChecking(now);
        }

        if (status >= DocumentStatus.Extracting)
        {
            document.BeginExtracting(DocumentFormat.Markdown, now);
        }

        if (status >= DocumentStatus.Chunking)
        {
            document.BeginChunking(now);
        }

        if (status == DocumentStatus.Ready)
        {
            document.Complete(3, now);
        }

        return document;
    }
}
