namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// A finished deck. <paramref name="NarrativeSource"/> is <c>Agent</c> when the AI wrote the wording and <c>Fallback</c> when the
/// deck uses fixed text; the figures are the plan's either way.
/// </summary>
public sealed record PlanDeckFile(byte[] Content, string FileName, string NarrativeSource);
