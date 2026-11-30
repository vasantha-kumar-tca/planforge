namespace ReqMapper.Application.Documents.DeleteRequirementsDocument;

public sealed record DeleteRequirementsDocumentCommand(Guid ProjectId, Guid DocumentId);
