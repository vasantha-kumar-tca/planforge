namespace PlanForge.Application.Models.Documents;

/// <summary>A document's stored file, ready to send. The caller disposes <see cref="Content"/>.</summary>
/// <param name="Content">A readable stream over the original bytes.</param>
/// <param name="ContentType">Chosen from what the bytes are, never from the file name or the upload.</param>
/// <param name="FileName">The name to offer when saving; a pasted document ends in <c>.txt</c>.</param>
public sealed record DocumentFile(Stream Content, string ContentType, string FileName);
