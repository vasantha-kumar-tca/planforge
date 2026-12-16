namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>The text the Intake Checker judges, grouped per document in run order.</summary>
internal sealed record IntakeSample(IReadOnlyList<IntakeSampleDocument> Documents);

/// <summary>The sampled excerpts of one document.</summary>
/// <param name="Number">The number the model sees, from 1 in run order (the document's ordinal plus one).</param>
/// <param name="FileName">The file name. Only C# uses it; it is never sent to the model.</param>
/// <param name="Excerpts">The sampled chunk texts, in reading order.</param>
internal sealed record IntakeSampleDocument(int Number, string FileName, IReadOnlyList<string> Excerpts);
