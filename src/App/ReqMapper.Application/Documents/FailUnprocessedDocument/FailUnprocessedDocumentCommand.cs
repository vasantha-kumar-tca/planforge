using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Documents.FailUnprocessedDocument;

public sealed record FailUnprocessedDocumentCommand(DocumentId DocumentId);
