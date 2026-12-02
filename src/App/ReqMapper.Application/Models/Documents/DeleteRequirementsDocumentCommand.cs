namespace ReqMapper.Application.Models.Documents;

public sealed record DeleteRequirementsDocumentCommand(Guid ProjectId, Guid DocumentId);
