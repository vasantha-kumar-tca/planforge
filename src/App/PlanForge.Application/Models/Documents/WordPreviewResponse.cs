namespace PlanForge.Application.Models.Documents;

public sealed record WordPreviewResponse(IReadOnlyList<WordBlockResponse> Blocks, bool IsTruncated);
