using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Contracts.Models.Documents;

public sealed record RecoverInterruptedDocumentCommand(DocumentId DocumentId);
