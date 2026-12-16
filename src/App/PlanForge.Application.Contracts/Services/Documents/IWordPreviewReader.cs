using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Contracts.Services.Documents;

/// <summary>Port: reads a Word file into blocks a screen can show (headings, paragraphs, list items, tables).</summary>
public interface IWordPreviewReader
{
    /// <param name="docx">A seekable stream over the whole .docx file. Left open.</param>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>The blocks, or the failure of a damaged file or one over the package limits.</returns>
    Task<Result<WordPreview>> ReadAsync(Stream docx, CancellationToken cancellationToken);
}
