# Product blueprint

The source of truth for what ReqMapper should do. Technical decisions live in `docs/adr/`.

## Vision

An enterprise planning assistant that takes a **plain functional requirements document**,
translates it into the right **technology stack** (respecting explicitly mandated technology
first, then favouring available team skills), breaks it into **technical tasks**, maps those
tasks to a **multi-skilled resource pool**, flags **skill gaps**, and optionally exports a
**client-ready PowerPoint deck**.

## Tech stack

| Concern | Choice |
|---|---|
| Frontend | Angular: a clean 3-view workspace with live agent progress updates |
| Backend API | ASP.NET Core Web API (.NET 10) |
| Agent framework | Microsoft Agent Framework: multi-agent workflows, deterministic C# tools, human-in-the-loop checkpoints, modular Agent Skills |
| Storage | Local SQLite: resource pool, projects, saved plans |
| AI model (zero cost) | GitHub Models or local Ollama, swappable to Azure AI Foundry |
| Observability (optional) | .NET Aspire dashboard for live agent tracing |
| Presentation add-on (optional) | Template-driven `.pptx` generation (e.g. ShapeCrawler) |

## End-to-end agent workflow

```mermaid
flowchart TD
    In["Functional requirements document + registered resource pool"] --> A1
    A1["1. Solution Architect agent<br/>Mandated tech first; best fit for the rest from pool skills"] --> C1
    C1{{"Human checkpoint 1<br/>Review tech blueprint, override choices, approve"}} --> A2
    A2["2. Task Decomposer agent<br/>Technical tasks aligned to the approved stack"] --> A3
    A3["3. Resource Matcher agent<br/>Assign tasks within strict hour limits"] --> A4
    A4["4. Gap & Risk Reviewer agent<br/>Missing skills, overloaded engineers, bottlenecks"] --> C2
    C2{{"Human checkpoint 2<br/>Allocation board, What-If chat, finalise plan"}} --> A5
    A5["5. Optional: Presentation agent + PPT skill<br/>6-slide executive .pptx"]
```

## Core modules

1. **Resource Pool Manager**: add/edit team members with multiple skills (e.g. `.NET`,
   `Angular`, `React`, `Go`), proficiency (`Junior`/`Mid`/`Senior`) and weekly capacity.
2. **Guided Planning Wizard (3 steps)**
   - *Input*: paste or upload a functional requirements document (plus 2–3 sample documents).
   - *Tech Blueprint Review*: technologies tagged *Mandated*, *Pool-Aligned* or *Potential Gap*,
     with the option to swap choices.
   - *Allocation Dashboard*: assigned tasks, per-developer utilisation bars, skill gap alerts.
3. **What-If re-balancing chat**: e.g. "Rahul is on leave next week, reassign his tasks".
4. **Executive Deck add-on (optional)**: one-click `.pptx` export with *Executive* or
   *Technical* tone.

## Roadmap

| Day | Goal |
|---|---|
| 1 | Foundation: workspace, LLM provider, Resource Pool CRUD with 8–10 realistic sample profiles |
| 2 | Solution Architect agent (mandates first, pool-aware) and Checkpoint 1 in Angular |
| 3 | Task Decomposer and Resource Matcher agents, with deterministic C# capacity checks |
| 4 | Gap & Risk Reviewer agent and the Allocation Dashboard |
| 5 | Live agent progress streaming and the What-If chat (Checkpoint 2) |
| 6 | Optional: Presentation skill (`SKILL.md` + 6-slide template), `.pptx` download |
| 7 | Polish: OpenTelemetry/Aspire tracing, 3 showcase scenarios, 3-minute demo video |

## Demo moments

1. **Mandate vs. pool intelligence**: the architect honours an explicit requirement (e.g. `Go`)
   and picks `Angular + .NET` for unspecified layers because the pool has those skills.
2. **Zero-hallucination capacity control**: a multi-skilled senior is balanced against
   specialists without exceeding anyone's weekly hours.
3. **Honest skill gap detection**: an unassignable task is flagged with a hiring/upskilling
   recommendation instead of a bad assignment.
4. **One-click executive deck**: stack, task breakdown and team plan exported in seconds.
