using PlanForge.Domain.Documents;

namespace PlanForge.Application.Contracts.Models.Documents;

public sealed record RecoverInterruptedDocumentCommand(DocumentId DocumentId);
