namespace ReqMapper.Application.Models.Documents;

/// <summary>
/// What the preview dialog shows. <see cref="Kind"/> is <c>Pdf</c>, <c>Word</c> or <c>Text</c>;
/// <see cref="Word"/> is set only for Word and <see cref="Text"/> only for Text. A PDF is shown from its file.
/// </summary>
public sealed record DocumentPreviewResponse(
    Guid DocumentId,
    string FileName,
    string Kind,
    WordPreviewResponse? Word,
    TextPreviewResponse? Text);
