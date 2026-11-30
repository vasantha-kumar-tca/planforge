namespace ReqMapper.Application.Documents.UploadRequirementsDocument;

/// <param name="ProjectId">The project the document is added to.</param>
/// <param name="FileName">The name the client sent; <see langword="null"/> or blank for pasted text.</param>
/// <param name="Content">The bytes. The handler reads them once and does not dispose the stream.</param>
/// <param name="DeclaredLength">The length the client announced, when it did; used to refuse a big upload before reading it.</param>
public sealed record UploadRequirementsDocumentCommand(Guid ProjectId, string? FileName, Stream Content, long? DeclaredLength);
