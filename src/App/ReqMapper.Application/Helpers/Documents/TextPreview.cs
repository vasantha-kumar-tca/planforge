namespace ReqMapper.Application.Helpers.Documents;

/// <summary>The text of a document, cut at a character limit.</summary>
public sealed record TextPreview(string Text, bool IsTruncated);
