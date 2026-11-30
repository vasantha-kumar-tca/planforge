namespace ReqMapper.Application.Documents;

/// <summary>What the first bytes of a file say it is, whatever its name claims.</summary>
public enum ContentSignature
{
    /// <summary>Valid UTF-8 text without NUL bytes.</summary>
    Text,

    /// <summary>Starts with <c>%PDF-</c>.</summary>
    Pdf,

    /// <summary>A ZIP package (DOCX, PPTX, XLSX and plain ZIP files).</summary>
    ZipPackage,

    /// <summary>An OLE compound file (legacy DOC, PPT, XLS).</summary>
    OleCompound,

    /// <summary>Looks like text but is not UTF-8 (UTF-16 or UTF-32 byte order mark, or invalid UTF-8).</summary>
    NotUtf8Text,

    /// <summary>Contains NUL bytes and matches no known format.</summary>
    Binary,
}
