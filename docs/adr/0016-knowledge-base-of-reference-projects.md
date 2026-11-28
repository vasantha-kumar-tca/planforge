# 0016. A knowledge base of reference projects, for precedents only

- **Status**: Proposed (deferred past v1 at gate 1, 2026-11-27; to be accepted when the
  knowledge base is scheduled)
- **Date**: 2026-11-27
- **Extends**: [ADR 0011](0011-large-document-ingestion-pipeline.md) (not superseded; this ADR
  narrows where retrieval may be used),
  [ADR 0010](0010-openai-compatible-endpoints-with-per-agent-models.md),
  [ADR 0012](0012-single-user-v1-with-ownership-seam.md)
- **Note (2026-11-27)**: [ADR 0019](0019-postgresql-on-localhost-for-the-app-database.md)
  moves the app database from SQLite to PostgreSQL. The vector store below ("the existing SQLite
  database", sqlite-vec as the later option, "breaks the one-command start") was written for
  SQLite and must be re-decided before this ADR is accepted: a `bytea`/`real[]` column searched
  in C# still works, and the pgvector extension becomes an option. Not redesigned yet.

## Context

Earlier plans hold useful experience: which stack was approved for a similar system, how a
similar task was broken down, how many hours it was estimated at. The Solution Architect and the
Task Decomposer could use it as precedent. ADR 0011 rejected retrieval *for the requirements
analysis*, because a mandate can hide in any passage, so every chunk must be read. That reason
still holds. Retrieval must also respect ownership (NFR-8), keep data local except what it must
send (NFR-6), and treat retrieved text as untrusted (NFR-4).

## Decision

- **Scope.** Retrieval supplies *precedents* to the Solution Architect and the Task Decomposer.
  It never replaces the chunk map, and a precedent can never produce a *Mandated* or
  *Preferred* tag: those need a verified quote from the current project's documents.
- **What is indexed, and when.** Only when the user marks a plan version as a **reference
  project**. Then C# builds knowledge items: one project summary (capabilities from the digest),
  one per blueprint choice (layer, technology, tag, rationale) and one per task (title, layer,
  skill, minimum proficiency, estimated hours). No member names, no assignments, no raw
  document chunks. Unmarking deletes the items. Indexing runs as a background job.
- **Embeddings, through a LiteLLM proxy.** Through `IEmbeddingGenerator<string, Embedding<float>>`
  from Microsoft.Extensions.AI, built in Infrastructure from an `Llm:Endpoints` entry that
  declares `Embeddings: true` (key required, as in ADR 0010), named in `Llm:Embeddings`
  (`Endpoint`, `Model`). That entry is a LiteLLM proxy, which routes embeddings to a provider
  that offers them; the code stays provider-neutral. Before RAG work starts, a check confirms
  that LiteLLM serves embeddings on the OpenAI-compatible `/v1/embeddings` path with the OpenAI
  .NET SDK. No fallback chain: vectors from different models cannot be compared. Each vector is
  stored with its model ID and dimensions; a model change triggers re-indexing.
- **Vector store: the existing SQLite database, searched in C#.** Vectors are a BLOB column on
  an owner-filtered `KnowledgeItemEmbedding` table (it is queried directly, so it carries
  `OwnerId`, ADR 0012). A query loads the current owner's vectors of one kind and model and ranks
  them with `TensorPrimitives.CosineSimilarity` (System.Numerics.Tensors,
  [evaluation](../dependencies/vector-search.md)), keeping results above a configured minimum
  similarity. This is exact search, enough for thousands of items per user.
- **Retrieval is done by C#, not as an LLM tool.** Executors build the query text
  deterministically (the digest's capabilities per layer; each approved blueprint layer for
  tasks) and call the port `IPrecedentSource` before the agent runs. Results go into the prompt
  as a delimited, untrusted data block with stable precedent IDs.
- **Citations.** Agents may cite precedent IDs. The verifier keeps only IDs retrieved in that
  step. For tasks, C# computes the minimum, median and maximum hours of the cited precedents
  for display; the estimate stays the agent's proposal, editable by the user.
- **Cold start and off switch.** With no reference projects, or no `Llm:Embeddings`
  configured, `IPrecedentSource` returns nothing (the library's default is `NoPrecedentSource`),
  the prompt says "no precedents", and the UI suggests marking a plan as a reference. An
  embedding failure at query time is a warning, never a failed run.
- **Sample reference projects.** Two labelled sample reference projects ship with this feature,
  so the demo shows precedents on a fresh install. They are not part of v1.
- **Timing.** v1 ships without the knowledge base. The v1 workflow has no precedent executors;
  the knowledge base adds them later as an extension of the graph (see the
  [plan](../plans/agentic-architecture.md#7-knowledge-base--rag-design-next-release-adr-0016)).

## Alternatives considered

- **sqlite-vec through `CommunityToolkit.VectorData.SqliteVec`**: indexed vector search in the
  same file, but the connector is preview and its native `sqlite-vec` package is an alpha from
  May 2025; the Semantic Kernel connector it replaces is deprecated.
- **A separate vector database (Qdrant, Chroma)**: another service to run; breaks the
  one-command start.
- **`Microsoft.Extensions.VectorData` abstractions now**: a good seam later, but implementing a
  `VectorStoreCollection` over EF Core is more code than the search itself.
- **Retrieval as an agent tool**: the LLM would choose queries, results would vary per run and
  the tool would be another injection path; C# queries are testable.
- **Index every past document chunk**: largest recall, but sends whole confidential documents
  to the embedding endpoint and mostly repeats the digest.

## Consequences

- Positive: plans improve with use; precedents are cited and checkable; no new service, no
  native extension; ownership filtering comes from the existing global query filter.
- Negative: reference-project text and query texts go to the embedding endpoint (NFR-6 must say
  so); brute-force search slows down well beyond ~50 000 items per user, which is when to revisit
  sqlite-vec; embeddings need a LiteLLM proxy in the setup (DeepSeek offers no known embeddings
  model and Gemini's OpenAI layer is unconfirmed for them), which is one more thing to run.
- Enforcement: persistence test that another owner's items are never returned (two contexts,
  two owners); unit tests for item building (no names), ranking, cold start and citation
  filtering; a test that a precedent cannot yield a Mandated or Preferred tag.
