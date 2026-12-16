namespace PlanForge.Application.Models.Documents;

/// <summary>One progress message as the client receives it. Status is the enum name.</summary>
public sealed record DocumentProgressEvent(
    Guid DocumentId, string Status, int? Percent, int? ChunkCount, DocumentFailureResponse? Failure);
