using System.Text;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Infrastructure.Tests.TestData;

/// <summary>Runs an extractor over bytes and flattens what comes out, so extractor tests read as input and output.</summary>
internal static class ExtractedText
{
    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    public static async Task<IReadOnlyList<Result<ExtractedPart>>> ReadAsync(
        IDocumentTextExtractor extractor, byte[] bytes, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(bytes);
        return await ReadAsync(extractor, stream, cancellationToken);
    }

    public static async Task<IReadOnlyList<Result<ExtractedPart>>> ReadAsync(
        IDocumentTextExtractor extractor, Stream stream, CancellationToken cancellationToken)
    {
        var results = new List<Result<ExtractedPart>>();
        await foreach (Result<ExtractedPart> result in extractor.ExtractAsync(stream, cancellationToken))
        {
            results.Add(result);
        }

        return results;
    }

    public static IReadOnlyList<ExtractedLine> LinesOf(IEnumerable<Result<ExtractedPart>> results) =>
        [.. results.SelectMany(result => result.Value.Lines)];
}
