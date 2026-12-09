namespace ReqMapper.Application.Models.Plans;

/// <summary>Asks for the deck of one plan version. <paramref name="Tone"/> is <c>executive</c> or <c>technical</c>, in any case.</summary>
public sealed record ExportPlanDeckRequest(Guid ProjectId, Guid VersionId, string? Tone);
