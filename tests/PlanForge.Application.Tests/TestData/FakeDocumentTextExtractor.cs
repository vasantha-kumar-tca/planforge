using System.Runtime.CompilerServices;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.TestData;

/// <summary>An extractor that hands out prepared results and remembers what it was asked and how far it was read.</summary>
internal sealed class FakeDocumentTextExtractor(
    IReadOnlyList<Result<ExtractedPart>> results,
    Func<ExtractionCandidate, bool>? accepts = null,
    IReadOnlyList<string>? acceptedExtensions = null,
    Exception? throwAfterResults = null) : IDocumentTextExtractor
{
    public DocumentFormat Format => DocumentFormat.Markdown;

    public IReadOnlyList<string> AcceptedExtensions { get; } = acceptedExtensions ?? [".md"];

    /// <summary>The last candidate <see cref="CanExtract"/> was asked about.</summary>
    public ExtractionCandidate? LastCandidate { get; private set; }

    /// <summary>How many results the consumer has pulled so far.</summary>
    public int ResultsPulled { get; private set; }

    public bool CanExtract(ExtractionCandidate candidate)
    {
        LastCandidate = candidate;
        return accepts is null || accepts(candidate);
    }

    public async IAsyncEnumerable<Result<ExtractedPart>> ExtractAsync(
        Stream content, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();

        foreach (Result<ExtractedPart> result in results)
        {
            ResultsPulled++;
            yield return result;
        }

        if (throwAfterResults is not null)
        {
            throw throwAfterResults;
        }
    }
}
