using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>
/// Reads the text sample the Intake Checker judges: at most <see cref="IntakeCheckOptions.MaxSampleCharacters"/>
/// characters in total. It reads in rounds of one chunk per document, so every document gets its first chunk before
/// any document gets a second one. A chunk is cut to the document's fair share (what is left divided by the documents
/// still to read in the round), so a large first chunk cannot starve later documents; a share a short document does not
/// use stays in the budget for the documents after it.
/// </summary>
/// <remarks>
/// Limit: a share is never below one character, so with more documents than the budget has characters (more than
/// 12,000 with the default) the early documents use up the budget one character each and the later documents are
/// skipped. A project has far fewer documents than that, so the sample stays fair in practice.
/// </remarks>
internal sealed class IntakeSampleReader(IRequirementsDocumentSource source, IOptions<PlanForgeAgentsOptions> options)
{
    public async Task<IntakeSample> ReadAsync(ProjectRef project, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(project);

        int remaining = options.Value.IntakeCheck.MaxSampleCharacters;
        int[] lastIndex = [.. project.DocumentIds.Select(_ => -1)];
        bool[] finished = new bool[project.DocumentIds.Count];
        List<string>[] excerpts = [.. project.DocumentIds.Select(_ => new List<string>())];
        string?[] fileNames = new string?[project.DocumentIds.Count];

        bool progressed = true;
        while (progressed && remaining > 0)
        {
            progressed = false;
            for (int ordinal = 0; ordinal < finished.Length && remaining > 0; ordinal++)
            {
                RequirementsChunk? chunk = finished[ordinal] ? null : await ReadNextAsync(project, ordinal, lastIndex[ordinal], cancellationToken);
                if (chunk is null)
                {
                    finished[ordinal] = true;
                    continue;
                }

                progressed = true;
                lastIndex[ordinal] = chunk.Position.ChunkIndex;
                int share = Math.Max(1, remaining / DocumentsLeft(finished, ordinal));
                string text = chunk.Text.Length <= share ? chunk.Text : chunk.Text[..share];
                excerpts[ordinal].Add(text);
                fileNames[ordinal] ??= chunk.Location.DocumentName;
                remaining -= text.Length;
            }
        }

        return new IntakeSample([.. excerpts
            .Select((texts, ordinal) => new IntakeSampleDocument(ordinal + 1, fileNames[ordinal] ?? string.Empty, texts))
            .Where(document => document.Excerpts.Count > 0)]);
    }

    /// <summary>How many documents, this one included, still take part in the round from this ordinal on. Never below one.</summary>
    private static int DocumentsLeft(bool[] finished, int ordinal) =>
        Math.Max(1, finished.Skip(ordinal).Count(isFinished => !isFinished));

    /// <summary>The next chunk of one document, or <see langword="null"/> when the document has no more. The port reads across documents, so a chunk of a later document counts as the end.</summary>
    private async Task<RequirementsChunk?> ReadNextAsync(ProjectRef project, int ordinal, int afterIndex, CancellationToken cancellationToken)
    {
        await foreach (RequirementsChunk chunk in source.ReadChunksAsync(project, new ChunkPosition(ordinal, afterIndex), maxCount: 1, cancellationToken))
        {
            return chunk.Position.DocumentOrdinal == ordinal ? chunk : null;
        }

        return null;
    }
}
