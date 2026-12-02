namespace ReqMapper.Application.Contracts.Models.Documents;

/// <summary>What the first bytes of a file say it is, whatever its name claims.</summary>
public enum ContentSignature
{
    /// <summary>Valid UTF-8 text without NUL bytes.</summary>
    Text,

    /// <summary>Starts with <c>%PDF-</c>.</summary>
    Pdf,

    /// <summary>
    /// Any ZIP file that is not a Word or PowerPoint document: <c>.zip</c>, <c>.xlsx</c> and the
    /// macro-enabled <c>.docm</c> and <c>.pptm</c>. Also what the sniffer says before the package is opened.
    /// </summary>
    ZipPackage,

    /// <summary>An Open XML package whose main part is a Word document (<c>.docx</c>).</summary>
    WordDocument,

    /// <summary>An Open XML package whose main part is a PowerPoint presentation (<c>.pptx</c>).</summary>
    PowerPointPresentation,

    /// <summary>An OLE compound file (legacy DOC, PPT, XLS).</summary>
    OleCompound,

    /// <summary>Looks like text but is not UTF-8 (UTF-16 or UTF-32 byte order mark, or invalid UTF-8).</summary>
    NotUtf8Text,

    /// <summary>Contains NUL bytes and matches no known format.</summary>
    Binary,
}
