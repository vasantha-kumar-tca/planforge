# 0032. Evidence cites the section where the verified quote starts

- **Status**: Accepted
- **Date**: 2026-12-01
- **Extends**: [ADR 0011](0011-large-document-ingestion-pipeline.md) (chunking) and
  [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md) (C# sets locations)

## Context

The ingestion chunker merges small neighbouring sections into one chunk so the Requirements
Analyst sees enough text per call. Each `RequirementsChunk` carried one `SourceLocation`, the
location of its first section. Every quote verified in that chunk therefore cited the first
section's page or heading, even when the quote came from a later section.

The demo showed the problem: an Azure mandate on page 2 was cited as page 1, because page 1's
short introduction and page 2's mandate were merged into one chunk. A wrong page undermines the
whole point of evidence: the user checks the quote in the document and cannot find it.

Two ways to fix it were on the table: make chunks smaller, or cite the location of each quote
inside its chunk. The user chose quote-level citation. The location must stay a C# decision; the
LLM never returns locations.

## Decision

We give each chunk the start of every section it merges, and the verifier cites the section in
which the verified quote starts.

- **Library contract** (public, in Abstractions):
  [`SectionStart(int CharacterOffset, SourceLocation Location)`](../../src/Agents/PlanForge.Agents.Abstractions/Planning/SectionStart.cs)
  and `RequirementsChunk.Sections { get; init; } = []`. Offsets are 0-based indexes into
  `Text`, sorted ascending, and the first one is 0. An empty list means "use the chunk's
  `Location`", so hosts that do not track sections keep working.
- **Verifier**: `QuoteVerifier` matches on whitespace-normalised text. It maps the normalised
  match offset back to the offset in the original text, and
  [`SectionLocator`](../../src/Agents/PlanForge.Agents/Analysis/SectionLocator.cs) picks the
  last section whose offset is at or before it.
- **Host**: the domain records each merged section as a
  [`ChunkSection`](../../src/App/PlanForge.Domain/Documents/ChunkSection.cs); Infrastructure
  stores the list as a `jsonb` column on `DocumentChunks` (migration `AddChunkSections`), and
  `EfRequirementsDocumentSource` maps it to `SectionStart`. Rows written before the migration get
  `[]`.
- **Duplicates**: the first occurrence of a quote decides its location, both within one chunk
  (first match) and across chunks in `EvidenceReducer` (first in chunk order). This keeps the
  digest the same for any completion order.

## Alternatives considered

- **Smaller chunks, one section each**: every chunk has an exact location without new contract
  fields. Rejected: tiny sections (a two-line heading, a short table) give the Analyst too little
  context and multiply LLM calls and cost.
- **Ask the LLM for the page**: rejected by ADR 0014. The model cannot be trusted to report a
  location, and C# can compute it exactly.
- **A page range on `SourceLocation`** (first to last page of the chunk): honest but vague. The
  user still has to search several pages, and it does not handle heading paths.

## Consequences

- Positive: a quote names the page, slide or heading where it actually starts. The demo mandate
  is cited as page 2.
- Positive: the contract change is additive. `Sections` is an `init` property with an empty
  default, so existing hosts compile and behave as before without setting it.
- Negative: chunks stored before `AddChunkSections` keep chunk-level locations until their
  document is re-ingested (deleted and uploaded again). There is no backfill.
- Negative: a quote that crosses a section boundary cites only the section where it starts.
- Enforcement: Agents tests for the verifier and the reducer (section chosen by quote offset,
  first occurrence wins), chunker and domain tests for the recorded offsets, and Infrastructure
  tests for the `jsonb` round trip and its mapping in `EfRequirementsDocumentSource`. Review
  checks that no location comes from LLM output.
