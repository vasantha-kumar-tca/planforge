using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Infrastructure.Tests.TestData;

/// <summary>
/// An extractor for the test-only extension <c>.scripted</c>, so a test can make ingestion hang or
/// throw at a known moment. The file content is the script: <see cref="ThrowScript"/> throws, <see cref="ForeignCancellationScript"/> throws a cancellation that is not the job's, <see cref="ConcurrencyScript"/> throws a concurrency conflict,
/// anything else waits until the job is stopped. Real extractors never see this extension.
/// </summary>
internal sealed class ScriptedExtractor : IDocumentTextExtractor
{
    public const string Extension = ".scripted";
    public const string ThrowScript = "throw";
    public const string BlockScript = "block";
    public const string ForeignCancellationScript = "foreign-cancel";
    public const string ConcurrencyScript = "concurrency";

    private readonly TaskCompletionSource _blocked = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Fully qualified: the DocumentFormat.OpenXml package puts a namespace of the same name in scope.
    public Domain.Documents.DocumentFormat Format => Domain.Documents.DocumentFormat.PlainText;

    public IReadOnlyList<string> AcceptedExtensions { get; } = [Extension];

    /// <summary>Completes when an extraction is waiting to be stopped.</summary>
    public Task Blocked => _blocked.Task;

    public bool CanExtract(ExtractionCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        return candidate.Extension == Extension;
    }

    public async IAsyncEnumerable<Result<ExtractedPart>> ExtractAsync(
        Stream content, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        using var reader = new StreamReader(content);
        string script = await reader.ReadToEndAsync(cancellationToken);
        if (script == ThrowScript)
        {
            throw new InvalidOperationException("The scripted extractor failed on purpose.");
        }

        if (script == ConcurrencyScript)
        {
            // Like a document deleted under the save: the row the job updates is gone.
            throw new DbUpdateConcurrencyException("The row vanished under the save.");
        }

        if (script == ForeignCancellationScript)
        {
            // Like an HTTP or database timeout: a cancellation that is not the job's own token.
            throw new OperationCanceledException("A timeout that is not the job's token.");
        }

        _blocked.TrySetResult();
        await Task.Delay(Timeout.Infinite, cancellationToken);
        yield break;
    }
}
