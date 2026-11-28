# Dependency evaluation: embeddings and vector search

Supports [ADR 0016](../adr/0016-knowledge-base-of-reference-projects.md). Evaluated 2026-11-27
with the `evaluate-dependency` checklist. **Nothing has been added to any project yet.**

> **Note (2026-11-27)**: the app database moves from SQLite to PostgreSQL
> ([ADR 0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md), user decision).
> The vector-store row and the sqlite-vec entries below assume SQLite and are not valid as
> written. Not redesigned here: before the knowledge base is scheduled, re-evaluate a plain
> column searched in C# against the pgvector extension (`Pgvector.EntityFrameworkCore`, and an
> image that ships pgvector instead of `postgres:18`).

## Recommendation

| Concern | Package | Verdict |
|---|---|---|
| Embedding client | none new: `Microsoft.Extensions.AI.OpenAI` (already [evaluated](openai-compatible-client.md) for ADR 0010) | reuse |
| Similarity ranking | System.Numerics.Tensors 10.0.x | **ADOPT WITH CONDITIONS** |
| Vector store | none: a BLOB column in the existing SQLite database | no package |
| sqlite-vec connector | CommunityToolkit.VectorData.SqliteVec 1.0.4-preview | **AVOID** (first knowledge-base release) |
| SK sqlite connector | Microsoft.SemanticKernel.Connectors.SqliteVec 1.74.0-preview | **AVOID** |
| Vector abstractions | Microsoft.Extensions.VectorData.Abstractions 11.0.1 | not adopted directly (first knowledge-base release) |

## Embedding client

The OpenAI .NET SDK's `EmbeddingClient`, adapted with `AsIEmbeddingGenerator()` from
`Microsoft.Extensions.AI.OpenAI`, gives an `IEmbeddingGenerator<string, Embedding<float>>`
([IEmbeddingGenerator](https://learn.microsoft.com/dotnet/ai/iembeddinggenerator)). Same
packages, same Infrastructure-only boundary as the chat clients. Decided at gate 1: embeddings
go through a LiteLLM proxy (DeepSeek documents none; Gemini's OpenAI layer is not confirmed for
embeddings). Before the knowledge base is built (next release), confirm that LiteLLM serves
`/v1/embeddings` with the OpenAI .NET SDK.

## System.Numerics.Tensors

```
Package: System.Numerics.Tensors 10.0.x   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: TensorPrimitives.CosineSimilarity ranks stored vectors with SIMD and
  reads as what it does. A hand-written dot-product loop is the alternative (a few lines,
  slower, one more thing to test).
Licence: MIT (Microsoft, dotnet/runtime; https://www.nuget.org/packages/System.Numerics.Tensors).
Maintenance: Microsoft runtime package; 11.0.0 on 2026-11-10; ~79.9 M downloads.
Compatibility: net10.0 build, no dependencies on net10.0.
Allowed in: ReqMapper.Infrastructure only.
Conditions: stay on the 10.0.x runtime line (ADR 0006) unless central transitive pinning
  forces 11.x through Microsoft.Extensions.AI; record which in the change.
```

## Avoided

- **CommunityToolkit.VectorData.SqliteVec 1.0.4-preview** (MIT, Microsoft.Toolkit /
  dotnetfoundation, ~13.6 K downloads): prerelease, and it depends on `sqlite-vec`
  0.1.7-alpha.2.1, an alpha native package last released 2025-05-09
  ([NuGet](https://www.nuget.org/packages/sqlite-vec/)); it also pins its own
  `SQLitePCLRaw.bundle_e_sqlite3`, which may conflict with EF Core's. Revisit when the item
  count per user makes brute-force search too slow (~50 000).
- **Microsoft.SemanticKernel.Connectors.SqliteVec**: deprecated on NuGet in favour of the
  toolkit package above ([NuGet](https://www.nuget.org/packages/Microsoft.SemanticKernel.Connectors.SqliteVec)).
- **Microsoft.Extensions.VectorData.Abstractions** (MIT, stable 11.0.1): arrives transitively
  through Microsoft.Agents.AI.Workflows, but we do not implement its `VectorStoreCollection`
  over EF Core in the first knowledge-base release; our Application port `IKnowledgeIndex` is
  the seam for a later move.
- **External vector databases (Qdrant, Chroma)**: an extra service to run, against the
  one-command start.
