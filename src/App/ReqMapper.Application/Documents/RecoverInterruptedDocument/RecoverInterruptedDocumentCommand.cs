using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Documents.RecoverInterruptedDocument;

public sealed record RecoverInterruptedDocumentCommand(DocumentId DocumentId);
