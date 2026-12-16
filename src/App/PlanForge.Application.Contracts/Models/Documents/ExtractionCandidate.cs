using PlanForge.Domain.Documents;

namespace PlanForge.Application.Contracts.Models.Documents;

/// <summary>What an extractor needs to know to say whether it can read a document.</summary>
/// <param name="Signature">What the first bytes say the file is.</param>
/// <param name="Extension">The display file name's extension, lower case with the dot; empty when there is none.</param>
/// <param name="Source">Uploaded file or pasted text.</param>
public sealed record ExtractionCandidate(ContentSignature Signature, string Extension, DocumentSource Source);
