using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;

namespace PlanForge.Application.Contracts.Models.Documents;

/// <summary>One queued unit of work: process this document, as this owner.</summary>
public sealed record IngestionJob(DocumentId DocumentId, UserId OwnerId);
