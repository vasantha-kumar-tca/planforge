namespace ReqMapper.Domain.Documents;

/// <summary>The format of a document, known once an extractor has been chosen.</summary>
public enum DocumentFormat
{
    PlainText,
    Markdown,
    Pdf,
    Docx,
    Pptx,
}
