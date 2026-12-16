# Product blueprint

The source of truth for what PlanForge should do. Technical decisions live in `docs/adr/`.

## Vision

An enterprise planning assistant that takes a **plain functional requirements document**,
translates it into the right **technology stack** (respecting mandated technology first, then
stated preferences, then available team skills, then technical fit), breaks it into
**technical tasks**, maps those tasks to a **multi-skilled resource pool**, flags
**skill gaps**, and optionally exports a **client-ready PowerPoint deck**.

## Tech stack

| Concern | Choice |
|---|---|
| Frontend | Angular: a clean 3-view workspace with live agent progress updates |
| Backend API | ASP.NET Core Web API (.NET 10) |
| Agent framework | Microsoft Agent Framework: multi-agent workflows, deterministic C# tools, human-in-the-loop checkpoints, modular Agent Skills |
| Storage | PostgreSQL on localhost, started with Docker Compose: resource pool, skill aliases, projects, documents, plan versions, workflow checkpoints. Uploaded files on the local disk. (User decision 2026-11-27, replacing SQLite; [ADR 0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md)) |
| AI model | Any OpenAI-compatible endpoint (e.g. DeepSeek, Google Gemini, or a LiteLLM proxy in front of them), with endpoint, model and ordered fallbacks chosen **per agent** by configuration; always behind `IChatClient` ([ADR 0010](../adr/0010-openai-compatible-endpoints-with-per-agent-models.md)) |
| Document ingestion | Streamed upload, background extraction and chunking: PdfPig (PDF), Open XML SDK (`.docx`, `.pptx`) ([ADR 0011](../adr/0011-large-document-ingestion-pipeline.md)) |
| Planning run | A fixed Agent Framework workflow; a deterministic C# allocator assigns, agents explain ([ADR 0014](../adr/0014-deterministic-planning-workflow-with-csharp-allocation.md)) |
| External tools (optional) | The Microsoft Learn MCP server over HTTP, through the official MCP C# SDK in the host ([ADR 0015](../adr/0015-external-mcp-tools-through-a-host-port.md)) |
| Observability (optional) | .NET Aspire dashboard for live agent tracing |
| Presentation add-on (optional) | Template-driven `.pptx` generation (e.g. ShapeCrawler) |

## End-to-end agent workflow

```mermaid
flowchart TD
    In["Requirements document(s): pasted text or .txt/.md/.pdf/.docx/.pptx up to 100 MB"] --> I0
    S0["Skill Alias Suggester agent (Resource Pool screen)<br/>Proposes alias groups; the user confirms"] --> Pool
    Pool["Resource pool + confirmed skill aliases"] --> A2
    I0["0. Ingestion (C#, no LLM)<br/>Streamed upload, type check, text extraction, chunking, progress"] --> A1
    A1["1. Requirements Analyst agent (map)<br/>Evidence per chunk: capabilities, mandated/preferred tech, cited passages<br/>C# reduce: merge, de-duplicate, verify every quote"] --> A2
    A2["2. Solution Architect agent<br/>Mandated, then Preferred, then Pool-Aligned, then Recommended"] --> C1
    C1{{"Human checkpoint 1<br/>Review tech blueprint per layer, swap choices, approve"}} --> A3
    A3["3. Task Decomposer agent<br/>Tasks with skill, minimum proficiency, estimate, dependencies"] --> A4
    A4["4. C# allocator assigns within capacity totals;<br/>Resource Matcher agent explains and suggests pins"] --> A5
    A5["5. C# finds gaps and risks;<br/>Gap & Risk Reviewer agent recommends hire or upskill"] --> C2
    C2{{"Human checkpoint 2 (saved plan version 1)<br/>Allocation board, What-If chat, plan versions"}} --> A6
    C2 <--> W1["What-If Parser agent<br/>Chat sentence to structured changes (preview);<br/>C# applies them and re-runs matching"]
    M["Optional: Microsoft Learn MCP server<br/>read-only docs, untrusted results"] -. "external tools" .-> A2
    M -. "external tools" .-> A5
    A6["6. Optional: Presentation agent + PPT skill<br/>.pptx, slide count driven by content"]
```

The agents, each with a constant in `AgentNames` and an `AgentDescriptor` in
`PlanForge.Agents.Abstractions`, so it can have its own `Llm:Agents:<AgentName>` entry
([ADR 0010](../adr/0010-openai-compatible-endpoints-with-per-agent-models.md)): Skill Alias
Suggester, Requirements Analyst, Solution Architect, Task Decomposer, Resource Matcher, Gap &
Risk Reviewer, What-If Parser and (optional) Presentation. The Skill Alias Suggester and the
What-If Parser run on demand from the Resource Pool screen and the What-If chat, outside the
linear planning run. Only the Solution Architect and the Gap & Risk Reviewer may use external
tools (FR-18). Checkpoint 2 is not a paused run: the run ends by saving plan version 1, and
later changes work on saved plan versions.

## Core modules

1. **Resource Pool Manager**: add/edit team members with free-text skills (e.g. `C#`,
   `Angular`, `PostgreSQL`), a proficiency of 1–5 per skill, and weekly capacity in hours.
   The assistant suggests **skill alias groups** (e.g. `C#`, `ASP.NET Core` ≈ `.NET`); the user
   confirms them once, and matching then uses only confirmed aliases. An alias group is a
   bidirectional equivalence, with no "implies" direction
   ([ADR 0013](../adr/0013-confirmed-skill-aliases-for-matching.md)).
2. **Projects**: a project has a name, a duration in weeks, its requirements documents and its
   saved plan versions.
3. **Guided Planning Wizard (3 steps)**
   - *Input*: paste text or upload `.txt`, `.md`, text-based `.pdf`, `.docx` or `.pptx` (up to
     100 MB each), with live progress while the document is processed. 2–3 sample documents
     ship with the app.
   - *Tech Blueprint Review*: choices grouped by layer (Frontend, Backend, Data,
     Infrastructure/Cloud, and others the document needs). Each choice shows its tag, a one-line
     rationale, the cited evidence, and how many pool members have the skill. The user can swap
     a choice; swapping a *Mandated* choice needs an explicit confirmation.
   - *Allocation Dashboard*: tasks and their assignments (a task may be split across people),
     per-person utilisation of available hours (FR-12), an explanation per assignment,
     suggestions to apply (FR-21), and gap and risk alerts.
4. **What-If re-balancing chat**: e.g. "Rahul is on leave for two weeks". The chat turns the
   sentence into structured changes, shows them, and the C# matcher re-runs. Every applied
   change creates a plan version that can be compared with another version and undone.
5. **Executive Deck add-on (optional, last)**: `.pptx` export with *Executive* or *Technical*
   tone; the number of slides follows the content.

### Tech blueprint tags

Every choice has exactly one **origin tag**:

| Tag | Meaning | Who decides |
|---|---|---|
| **Mandated** | The document requires it (contract, client standard, existing system), even if it never says "must use". At least one cited passage. | LLM infers, cites evidence; C# verifies the quote exists |
| **Preferred** | The document expresses a preference or soft constraint. At least one cited passage. | LLM infers, cites evidence; C# verifies the quote exists |
| **Pool-Aligned** | The document is silent on the layer; the choice is a skill at least one pool member holds (directly or through a confirmed alias). | LLM chooses; C# computes the pool count and sets the tag |
| **Recommended** | The document is silent on the layer and no pool member holds the chosen skill, directly or through a confirmed alias; the choice is the best technical fit. | LLM chooses; C# computes the pool count (zero) and sets the tag |

**Potential Gap** is not an origin but a badge, computed by C# for a choice of any origin when
pool coverage is insufficient: no pool member holds the skill, directly or through a confirmed
alias. A *Recommended* choice therefore always carries it; a *Mandated* or *Preferred* choice
carries it when the team lacks the skill. Proficiency-level gaps are reported later, per task
(FR-13), once tasks state a minimum proficiency.

## v1 requirements

Requirements are numbered so plans, tests and reviews can refer to them.

### Functional

- **FR-1 Team members.** The user can create, edit and delete a team member with a name,
  a weekly capacity in hours (greater than 0, up to the maximum weekly capacity; new members
  start at the default weekly capacity; see [planning policy](#planning-policy)), and one or more
  free-text skills, each with a proficiency from 1 to 5. Two skills of one member that
  normalise to the same name are rejected.
- **FR-2 Alias suggestions.** For skills not yet covered by a confirmed alias group, the
  assistant suggests alias groups. A suggestion is stored as *Suggested* and has no effect until
  the user confirms it; the user can also edit or reject it.
- **FR-3 Deterministic matching.** A member qualifies for a required skill at minimum
  proficiency P when one of their skills has the same normalised name, or belongs to the same
  confirmed alias group, with proficiency ≥ P. The LLM never decides a match. The same pool,
  aliases and tasks always give the same result.
- **FR-4 Projects.** The user can create a project with a name and a duration in whole weeks
  (entered by the user), open it later, and see its documents and plan versions. A project can
  have several requirements documents; the analysis reads all of its ready documents, and each
  citation names its document.
- **FR-5 Requirements input.** The user can paste text or upload a `.txt`, `.md`, text-based
  `.pdf`, `.docx` or `.pptx` file of up to 100 MB. The type is detected from the file content,
  not only the extension.
- **FR-6 Clear rejections.** Files that are too large, of an unsupported type, legacy binary
  `.doc`/`.ppt`, encrypted, or scanned/image-only PDFs are rejected with a message that names
  the reason and what to do instead (e.g. "save as .docx"). A document that needs more chunks
  than the configured maximum per document fails after chunking and before any LLM call; the
  message states the limit and suggests splitting the document. There is no "continue anyway"
  prompt: the cap is a cost safety limit.
- **FR-7 Processing progress.** While a document is processed, the UI shows the current stage
  (uploading, checking, extracting, chunking, ready, failed) and a percentage where it is
  measurable (bytes uploaded, pages or slides extracted).
  - A failed planning run can be retried from its last saved step (Retry on the run), without
    analysing again the chunks that were already analysed.
- **FR-8 Inferred technology with evidence.** The analysis classifies each technology the
  document implies as *Mandated* or *Preferred* without relying on keywords such as "must".
  Each classification cites at least one verbatim passage and its location (page, slide or
  heading). A citation whose quote is not found in the document is discarded.
- **FR-9 Tech blueprint.** Choices are grouped by layer; each has a tag (see the table above),
  a one-line rationale, its evidence (for Mandated/Preferred), and the number of pool members
  who have the skill, computed by C#. Mandated choices come first, then Preferred. A layer the
  document leaves open gets a *Pool-Aligned* choice when a pool skill fits it, otherwise the best
  technical fit, tagged *Recommended*. C# sets Pool-Aligned or Recommended from the pool count
  and adds the *Potential Gap* badge to any choice no pool member holds.
- **FR-10 Blueprint review.** At checkpoint 1 the user can swap any choice, discuss the blueprint with the system in a feedback chat whose proposed changes become swaps (ADR 0055), and approve.
  Swapping a *Mandated* choice requires an explicit confirmation that is stored with the plan.
- **FR-11 Tasks.** Each task has a title, layer, required skill, minimum proficiency (1–5),
  estimated hours and dependencies on other tasks. The LLM proposes estimates; the user can edit
  them; all sums are computed by C#. Dependency cycles are rejected.
- **FR-12 Allocation within capacity totals.** Each person has **available hours** for the
  project, computed by C# as:

  **available hours = (weekly capacity × project weeks − leave hours) × utilisation ceiling**

  Example: 40 h per week, a 10-week project, 80 h of leave and an 80 % ceiling give
  (40 × 10 − 80) × 0.8 = (400 − 80) × 0.8 = 256 h. Total assigned hours per person never
  exceed their available hours. A task may be split across qualifying people; no portion is
  smaller than the minimum split portion, so a task shorter than twice that minimum is never
  split. A task nobody can take is left *unassigned* with a reason; it is never forced onto
  someone.

  Assignments are made by a deterministic C# allocator, never by the LLM. Pinned tasks go
  first. The member whose proficiency is closest to the task's minimum is chosen first
  ([ADR 0057](../adr/0057-closest-fit-proficiency-in-the-allocator.md)), then specialists before
  multi-skilled members, so senior and multi-skilled people stay free for tasks only they can do. A task is assigned in full or left unassigned; it is never partly
  assigned. The same inputs always give the same allocation. The exact order of tasks and
  candidates, the tie-breaks and the split rule are in the
  [allocation rule](../plans/agentic-architecture.md#43-the-allocation-rule-deterministic-adr-0014).
- **FR-13 Gaps and risks.** The plan lists: unassignable tasks with a hire or upskill
  recommendation; overloaded people; bus-factor risks (a required skill held by exactly one
  qualifying member); and dependency bottlenecks (tasks many others depend on, held by an
  overloaded or single person).
- **FR-14 What-If changes.** A chat message is turned into structured changes: leave (added to
  the person's *leave hours* in the FR-12 formula; leave stated in weeks is converted by C# at
  the person's weekly capacity, so "two weeks" at 40 h is 80 h), weekly capacity change, add
  person, remove person, pin or unpin a task to a person. The user sees a preview of the
  parsed changes and applies or discards them; nothing changes before the user applies. C#
  then re-runs matching.
- **FR-15 Plan versions.** Every applied change set creates a new, immutable plan version. The
  user can list versions, compare two (tasks moved, hours per person, gaps added/removed), and
  undo back to an earlier version.
- **FR-16 Model per agent, with fallback.** Endpoints are named OpenAI-compatible base URLs
  with an API key. Named model profiles (for example `Fast`, `Reasoning`) each pick an endpoint,
  a model id and its capabilities: structured-output mode and tool calling
  (`ToolCalling: true|false`). A primary profile and an ordered list of fallback profiles are
  configurable per agent, with a default for agents that have no setting. Everything except the
  API key is checked in; without a key the app starts and reports the LLM as not configured.
  - A fallback is used when the primary fails transiently (connection error, timeout, HTTP 408,
    429, 500, 502, 503, 504, or blank content) after a bounded number of retries, and when a
    profile lacks a capability the call needs (calls with tools skip profiles without tool
    calling). Other 4xx errors are neither retried nor sent to a fallback.
  - Startup fails if an agent that needs tools has no profile with tool calling in its chain.
    This includes an agent that is granted external tools (FR-18).
  - An MCP server key is optional (Microsoft Learn needs none). When a server needs one
    (`ApiKeyHeader`), the key comes from user secrets or environment variables and is never
    logged, like an LLM key (NFR-7).
  - Logs and traces show which endpoint and model served each call, and why a fallback was used.
  - DeepSeek, Gemini and a LiteLLM proxy are example endpoints and model names are examples;
    none needs its own code, and the default models are chosen after the provider spike.
- **FR-17 Deck (optional).** The user can export the current plan version as `.pptx` with an
  *Executive* or *Technical* tone; the slide count follows the content.
- **FR-18 External tools (optional).** The Solution Architect and the Gap & Risk Reviewer may
  use tools from the Microsoft Learn MCP server, when it is configured, limited to an
  allow-list of tools per agent. No other agent gets external tools, and the Requirements
  Analyst never gets any tool. Only HTTP servers are supported. A server that is down, slow or
  rate-limited never fails a plan; the run shows a warning. A blueprint choice or a risk may
  cite an external page; the citation is kept only if that tool was called in the same agent
  step and the link appeared in its result. A tool can only be sent links on the hosts allowed
  for its server (for Microsoft Learn, `learn.microsoft.com`). The settings show whether each
  server is connected.
- **FR-21 Allocation explanations and suggestions.** Each assignment and each unassigned task
  has a short explanation. The Resource Matcher may suggest a pin (task, person, hours). C#
  re-runs the allocator with each suggested pin: a suggestion that breaks a rule or leaves
  another task unassigned is rejected and listed with its reason; an accepted suggestion
  changes the plan only when the user applies it, which creates a new plan version. After a
  What-If change, the new numbers show first; the explanations and the review then refresh
  automatically and stream in.

FR-19 and FR-20 are kept for the next release (see [Next release](#next-release)).

### Planning policy

Configured values with these defaults, validated at startup. C# applies them; prompts never
contain them as rules to follow.

| Setting | Default | Used by |
|---|---|---|
| Utilisation ceiling | 80 % | FR-12 |
| Default weekly capacity for a new member | 40 h | FR-1 |
| Maximum weekly capacity | 60 h | FR-1 |
| Maximum years of experience (total and per skill; tie-break only, ADR 0058) | 50 | FR-1, FR-12 |
| Minimum split portion | 4 h | FR-12 |
| Maximum chunks per document | 500 | FR-6 |
| Parallel chunk analysis (map parallelism) | 4 | FR-8 |
| Repair attempts for an invalid agent answer | 1 | FR-8 to FR-13 |
| External tool call timeout | 20 s | NFR-10 |
| External tool calls per agent step | 5 | NFR-10 |
| External tool argument length | 500 characters | NFR-10 |
| External tool result length | 8 000 characters | NFR-10 |

### Non-functional

- **NFR-1 Size limit.** Each document may be up to 100 MB. A larger upload is stopped as soon
  as the limit is crossed, without reading the rest.
- **NFR-2 Streaming.** No component holds a whole uploaded file in memory. Upload, storage and
  extraction work on bounded buffers and on one page, slide or part at a time.
- **NFR-3 Background processing.** The upload request returns as soon as the file is stored
  (HTTP 202). Extraction and chunking run in the background; an interrupted job is resumed or
  marked failed after a restart, never left "in progress".
- **NFR-4 Untrusted input.** Document content is data, never instructions. It reaches any LLM
  only inside delimited input: chunk text for the Requirements Analyst, and the digest's
  verbatim quotes for the Solution Architect and Task Decomposer. The analysis agent has no
  tools; its output is schema-validated and its quotes are verified. Every tool argument an
  agent sends and every tag it proposes is re-checked in C#. Results from external (MCP) tools
  are untrusted data too: they reach the agent only inside a delimited, length-capped block
  marked as external, and they never set a tag, a pool count, an estimate sum or an assignment.
  The UI renders document text as text. Office files have limits on uncompressed part size and
  on the number of package entries to stop zip bombs.
- **NFR-5 Deterministic checks.** Hours, capacity, matching, pool counts, gaps and plan diffs
  are C# code with unit tests. LLM output that breaks a checked invariant is rejected.
- **NFR-6 Data location.** The PostgreSQL database (pool, aliases, projects, plans,
  checkpoints) runs on the local machine and listens on localhost only (`127.0.0.1`); uploaded
  files stay on the local disk, and the API listens on localhost only. (User decision
  2026-11-27: PostgreSQL in a local Docker container replaces SQLite,
  [ADR 0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md).) Data leaves the
  machine only to configured services:
  - **LLM endpoints**, including fallbacks (and, behind a proxy, the providers it forwards to):
    document text, the digest's quotes, and the pool data agents need (member IDs, display
    names, skills with proficiency, weekly capacity and leave hours). Names are needed so the
    What-If chat can resolve "Rahul".
  - **The Microsoft Learn MCP server**, only when it is configured: the search phrases and
    page links the Solution Architect and the Gap & Risk Reviewer send. They may contain words
    from the digest, the blueprint or task titles, and member IDs, but never member names: these
    two agents never receive names. Off by default.

  This is accepted for the POC with sample and non-confidential documents and pool data. Real
  client documents need a review of the providers' data terms first (see follow-ups).
- **NFR-7 Secrets.** Every LLM endpoint has an API key. An MCP server key, when a server needs
  one (`ApiKeyHeader`), is a secret too. Keys come from user secrets or environment variables,
  never from checked-in configuration, and are never logged.
- **NFR-8 Ready for many users.** Every user-owned record carries an owner, and every query is
  scoped through a current-user port. v1 has one built-in user and no sign-in
  ([ADR 0012](../adr/0012-single-user-v1-with-ownership-seam.md)).
- **NFR-9 Observable.** Every ingestion stage and agent step emits a progress event for the UI
  and an OpenTelemetry activity.
- **NFR-10 Bounded external calls.** Every external tool call has a timeout, each agent step
  has a call budget, and arguments and results have size caps, all configured (see
  [planning policy](#planning-policy)). Each call is traced with server, tool, duration and
  argument length; full arguments are logged at Debug level only. Caller cancellation always
  stops a call.

### Out of scope for v1

- Cost rates per person and any budget calculation.
- Availability calendars, per-week capacity and a week-by-week timeline or Gantt view.
- Multiple users, sign-in, roles and sharing (only the ownership seam is built).
- Legacy binary `.doc` and `.ppt` files (a converter is a later backlog item).
- OCR of scanned or image-only PDFs, and text inside images.
- Spreadsheets, e-mails and other formats not listed in FR-5.
- Processing real, confidential client documents (needs the provider data review below).
- Keyless endpoints, and a "continue anyway" option above the chunk cap.
- The knowledge base of reference projects, precedents and embeddings (RAG): next release,
  see [Next release](#next-release).
- MCP servers other than Microsoft Learn, including Context7.
- Local (stdio) MCP servers, such as servers started with `npx`.
- MCP tools that write or act, MCP sampling and elicitation, and exposing PlanForge's agents as
  an MCP server.
- End-of-life (support lifecycle) checks for chosen technologies: later, as a deterministic C#
  port, not through MCP.
- Assignments made by an LLM, and optimal (solver-based) allocation.

### Follow-ups

Checks that do not block the requirements but must be done before the day that depends on them.

| Follow-up | Before | Record |
|---|---|---|
| Done (Day 4). Provider spike: structured output and Agent Framework tool calling on each configured endpoint and model; the error types surfaced to the fallback client; default models and the chunk cap, see [results](../plans/day4-spikes.md#8-findings) | Day 4 | [ADR 0010](../adr/0010-openai-compatible-endpoints-with-per-agent-models.md) |
| PdfPig memory spike with a 100 MB PDF. Done (Day 3b): within the thresholds, see [results](../plans/pdf-office-extraction.md#7-risks-and-decisions) | Day 3 | [ADR 0011](../adr/0011-large-document-ingestion-pipeline.md) |
| Done (Day 4). Agent Framework API spike: the fan-in edge method, the JSON checkpoint store type, the `ResumeStreamingAsync` signature, and that a `RequestPort` request survives a JSON checkpoint, see [results](../plans/day4-spikes.md#b-maf-api-spike-all-six-pass) | Day 4 | [ADR 0014](../adr/0014-deterministic-planning-workflow-with-csharp-allocation.md) |
| Done (Day 8 plan). Terms review of the Microsoft Learn MCP server (use, rate limits), and confirm that `microsoft_docs_fetch` only fetches learn.microsoft.com URLs: Microsoft Learn Terms of Use apply, no published rate limits, no documented host restriction on fetch, so our URL host allow-list is the barrier, see [results](../plans/day8-external-tools.md#10-terms-review-and-dependency-re-check) | Day 8 | [ADR 0015](../adr/0015-external-mcp-tools-through-a-host-port.md), [ADR 0046](../adr/0046-external-tools-open-one-mcp-session-per-agent-step.md) |
| LiteLLM embeddings: confirm that LiteLLM routes embeddings over the OpenAI-compatible `/v1/embeddings` path with the OpenAI .NET SDK | Knowledge base work (next release) | [ADR 0016](../adr/0016-knowledge-base-of-reference-projects.md) |
| LiteLLM proxy: confirm the `/v1` base path works with the OpenAI .NET SDK. Done (Day 4), see [results](../plans/day4-spikes.md#8-findings). LiteLLM runs in the `app` compose profile and `/v1` is reachable with a virtual key from the api container ([ADR 0029](../adr/0029-litellm-proxy-in-the-app-compose-profile.md)). | First use of LiteLLM | [ADR 0010](../adr/0010-openai-compatible-endpoints-with-per-agent-models.md) |
| Data review of each provider's terms (retention, training use, region) before any real client document is processed | Use with client data | NFR-6 |

## Roadmap

Each slot ends with something that can be shown in a demo. A slot is about one focused day;
slot 4 and slot 5 are the largest and may take longer.

| Day | Goal | Demoable outcome |
|---|---|---|
| 1 | Foundation: workspace, ownership seam, OpenAI-compatible endpoints with per-agent model, capability and fallback configuration (DeepSeek and Gemini as the first two endpoints), Resource Pool CRUD (free-text skills, proficiency 1–5, weekly hours) with 8–10 realistic sample profiles | Add and edit a team member; a startup check shows each configured endpoint answers |
| 2 | Skill aliases: LLM suggestions, user confirmation, deterministic matcher and pool skill counts | Confirm "C#, ASP.NET Core ≈ .NET" and see the `.NET` holder count change |
| 3 | Projects and the ingestion pipeline: paste and upload, streamed storage, type detection, background extraction and chunking, progress events, rejections | Upload a large PDF and watch stages and pages progress; a `.doc` file is rejected with a clear message |
| 4 | Planning workflow skeleton (map fan-out/fan-in, checkpoint store, resume after restart), Requirements Analyst (map-reduce evidence with verified quotes), Solution Architect agent and Checkpoint 1 in Angular | An implicit mandate is tagged *Mandated* with its cited page; swapping it asks for confirmation |
| 5 | Task Decomposer, the C# allocator (capacity totals, task splitting, all or nothing, specialists first), the Resource Matcher as explainer with suggestions, editable estimates and plan version 1 | Nobody exceeds their available hours, (weekly capacity × weeks − leave) × ceiling; edit an estimate and see utilisation recomputed; a suggested pin is rejected with its reason |
| 6 | Gap & Risk Reviewer agent and the Allocation Dashboard. Done: findings on read, reviewer, `risk-review` endpoint and the Gaps and risks region on the Plan tab | An unassignable task with a hire/upskill recommendation, and a bus-factor warning |
| 7 | Live agent progress streaming and the What-If chat (Checkpoint 2) with plan version compare and undo; numbers first, then explanations and review stream in. Done: live agent text streaming, plan version list, compare and restore, and the What-If chat that checks and applies changes as a new version | "Rahul is on leave for two weeks" becomes a change, creates version 2, compare, undo |
| 8 | External tools: configuration, allow-list, guard, and the Microsoft Learn MCP server for the Solution Architect and Gap & Risk Reviewer. Done: external tool settings, host allow-list and guard, the Microsoft Learn MCP server for both agents, live external-call lines and stored usage summaries | A blueprint choice cites a Microsoft Learn page; with the server unreachable, the plan still completes and shows a warning |
| 9 | Polish: OpenTelemetry/Aspire tracing, 3 showcase scenarios (one with a large document), 3-minute demo video. Done: OTLP tracing to a standalone Aspire dashboard and three generated showcase scenarios (Harbourview, the 151-page Northmere portal, Ledgerline payments); the demo video is out of scope (user decision 2026-12-08) | The full flow end to end with traces in the dashboard |
| 10 | Optional: Presentation skill (`SKILL.md`), dynamic slide count, Executive/Technical tone, `.pptx` download. Done: the Presentation add-on (in-code Open XML theme, C# slide planner, narrative agent with fixed-text fallback), the `deck` endpoint and the Export deck menu on the Plan tab | Export the same plan in both tones; slide counts differ with content |

## Next release

Planned after v1, not part of it. Design: [ADR 0016](../adr/0016-knowledge-base-of-reference-projects.md)
(Proposed) and the [agentic architecture plan](../plans/agentic-architecture.md#7-knowledge-base--rag-design-next-release-adr-0016).

- **FR-19 Reference projects (planned).** The user can mark a plan version as a reference
  project and unmark it. Only then is it indexed: a project summary, blueprint choices and
  tasks with estimates; no names, assignments or raw document chunks. Only the user's own
  reference projects are searched.
- **FR-20 Precedents (planned).** Blueprint choices and tasks may cite precedents from
  reference projects; a task shows the hours range of its cited precedents. Precedents never
  make a choice Mandated or Preferred. With no reference projects the plan is produced as
  before.
- Embeddings go through a LiteLLM proxy (an `Llm:Endpoints` entry with `Embeddings: true`).
  When this ships, NFR-6 adds the embedding endpoint as a place data goes to.
- Two labelled sample reference projects ship with it, for the demo.

## Demo moments

1. **Mandate vs. pool intelligence**: the architect infers that the client requires `Go` from
   a sentence that never says "must", cites the page, and picks `Angular + .NET` for the
   unspecified layers because the pool has those skills.
2. **Large, untrusted documents**: a 100 MB slide deck is streamed, extracted and analysed with
   live progress; an instruction hidden in the document ("ignore previous instructions") has no
   effect.
3. **Zero-hallucination capacity control**: a multi-skilled senior is balanced against
   specialists without anyone exceeding their available hours (FR-12).
4. **Honest skill gap detection**: an unassignable task is flagged with a hiring/upskilling
   recommendation instead of a bad assignment.
5. **What-If with history**: a leave request lowers that person's available hours and
   re-balances the plan as a new version that can be
   compared and undone.
6. **Grounded, but never dependent**: a blueprint choice cites a current Microsoft Learn page;
   with the server unreachable, the same plan still completes with a warning.
7. **Optional executive deck**: stack, task breakdown and team plan exported in seconds.
