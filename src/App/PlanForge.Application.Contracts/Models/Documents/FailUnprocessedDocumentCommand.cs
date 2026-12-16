using PlanForge.Domain.Documents;

namespace PlanForge.Application.Contracts.Models.Documents;

public sealed record FailUnprocessedDocumentCommand(DocumentId DocumentId);
