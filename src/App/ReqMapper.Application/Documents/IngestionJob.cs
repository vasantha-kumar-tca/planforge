using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;

namespace ReqMapper.Application.Documents;

/// <summary>One queued unit of work: process this document, as this owner.</summary>
public sealed record IngestionJob(DocumentId DocumentId, UserId OwnerId);
