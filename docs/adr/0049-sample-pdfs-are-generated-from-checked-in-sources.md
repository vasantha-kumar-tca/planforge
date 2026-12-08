# 0049. Sample PDFs are generated from checked-in sources

- **Status**: Accepted (2026-12-08)
- **Date**: 2026-12-08

## Context

The demos use synthetic requirements PDFs in `samples/requirements/`. Day 9 adds two (a
~150-page public-sector portal spec and a mid-size fintech spec) next to Harbourview, which today
is a binary with no source. A binary nobody can regenerate drifts: a later edit is done by hand
in a PDF tool, page numbers move silently, and tests that cite "page 2" break or, worse, keep
passing against an old file. Writing 150 pages by hand is also impractical; public-sector specs
are long because of catalogues and field lists, which suit a table.

## Decision

- Each sample has a source in `samples/requirements/sources/`: Markdown (a small subset: `#`,
  `##`, paragraphs, `-` lists, an explicit `<!-- page -->` break) and, for the portal, one CSV
  service catalogue pulled in with a `<!-- catalogue: file.csv -->` line.
- One renderer, `SampleDocumentRenderer` in `tests/ReqMapper.Testing.Documents/Samples/`, turns a
  source into a PDF with PdfPig's `PdfDocumentBuilder` (already a dependency there; Standard 14
  Helvetica, A4, word wrap, page flow). It is compiled, analysed and tested with the solution.
- `samples/requirements/generate-samples.cs` is a .NET 10 file-based app (`dotnet run
  samples/requirements/generate-samples.cs`) that references that project with `#:project` and
  writes every PDF. It holds no rendering logic.
- A drift test renders every source in memory and compares it with the committed PDF (text per
  page and page count). A changed source without a regenerated PDF fails the build.
- Harbourview gets a source that reproduces its text and is regenerated; its mandate stays on
  page 2.

## Alternatives considered

- **Hand-made PDFs (word processor export)**: not reproducible, no diff, breaks "no hand-edited
  binaries without a source".
- **A generator console project in the solution**: works, but a new project for a one-off tool,
  with its own csproj and architecture-test entry. The file-based app needs none.
- **Python or Node PDF libraries (ReportLab, pdfkit)**: a new runtime and package for the repo;
  Python is blocked by a hook. PdfPig is already pinned.
- **Generate the PDFs at test time only, commit nothing**: the demo user needs a file to upload.

## Consequences

- Positive: reviewable text diffs; page numbers cited in the README are checked by a test; no new
  package.
- Negative: PdfPig's builder is basic (no bold, no tables), so samples look plain. The generator
  reaches into a test library, which is acceptable because samples are test data.
- Enforcement: the drift test in `ReqMapper.Infrastructure.Tests`; review checks that a PDF change
  comes with its source change.
