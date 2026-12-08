# Sample requirements

Synthetic requirements documents for trying the planning workflow with the seeded team (nine people; see `SampleTeam`). Upload one to a project, start a planning run and watch it in the app and, with `docker compose up`, in the trace dashboard at <http://127.0.0.1:18888> (Traces, filter by `reqmapper.run.id`). The app does not load these files itself.

The PDFs are generated from `sources/` (ADR 0049). Edit a source, then run `dotnet run samples/requirements/generate-samples.cs` and commit both; a test fails if they differ.

| Sample | Pages | What it shows |
|---|---|---|
| `harbourview-library-requirements.pdf` | 3 | An implicit mandate. The hosting sentence on page 2 never says "must use", yet the analyst reports Azure as Mandated and cites page 2. |
| `northmere-citizen-portal-requirements.pdf` | 151 | A long document. Ingestion shows page-based progress and several chunks; the mandate on page 6 ("built with .NET and Angular, store data in PostgreSQL and run on the council's Azure tenant") is found among 150 pages and tagged Mandated with its page. Pages 1-41 are written text; pages 42-151 are a catalogue of 220 services. With the seeded team only Priya Nair holds .NET, so expect a .NET bus-factor warning; Angular, PostgreSQL and Azure each have two or more holders. |
| `ledgerline-payments-requirements.pdf` | 11 | Skill gaps and risks. The ledger is "written in Go" and nobody on the team has Go, so its task stays unassigned with a hire or upskill recommendation. Kafka is held only by Daniel Okafor, so the event stream is a bus-factor warning. The back office is Angular, which the team covers. |

Where to look in the dashboard: one trace per planning run; under it a job span for the start and one for the resume after the blueprint review, a stage span per workflow step, an agent step span per agent with its LLM call spans (model, duration, tokens) and an external-tool span when a tool is used. A document upload is its own trace with checking, extracting and chunking spans that carry page counts. No span holds document text or prompts.
