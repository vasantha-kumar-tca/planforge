namespace ReqMapper.Application.Contracts.Models.Documents;

/// <summary>
/// How big an Open XML package (DOCX, PPTX) may be before we refuse to open it, the guard against
/// zip bombs. The host reads the numbers from configuration (<c>Ingestion</c>).
/// </summary>
/// <param name="MaxEntries">The most entries (internal parts) a ZIP file may have.</param>
/// <param name="MaxPartBytes">The most bytes one part may have once unpacked.</param>
/// <param name="MaxElementCharacters">The most characters of markup one paragraph, shape or style may have, counted as it is copied. It does not bound a single text node or attribute value; <c>MaxPartBytes</c> does.</param>
public sealed record PackageLimits(int MaxEntries, long MaxPartBytes, int MaxElementCharacters);
