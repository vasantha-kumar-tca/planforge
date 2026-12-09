# Plan: Export the plan version as a PowerPoint deck (Day 10)

## 1. Goal

A delivery manager downloads the plan version on screen as a `.pptx`, Executive or Technical.
C# builds every slide and figure; the agent writes prose only, and when it fails the deck uses
fixed wording. Satisfies AC 1-10. Package choice:
[pptx-rendering](../dependencies/pptx-rendering.md).

## 2. Design

- **Agents.Abstractions** `Presentation/`: facade `IDeckGenerator` and its records (§3). Library
  types only; no plan DTOs from the app.
- **Agents.Presentation** (references Abstractions, MAF, `DocumentFormat.OpenXml`; all internal
  except `AddReqMapperPresentation`):
  - `Skills/PlanDeck/SKILL.md` (embedded resource): the agent's instructions per tone and the
    `DeckNarrative` schema; requirement text is never passed in.
  - `DeckPlanner`: deterministic outline. Picks sections per tone, splits tables into pages,
    omits empty sections, applies the caps (§3.4). Returns `DeckOutline` (slides with kind, title,
    rows, optional summary line).
  - `PresentationAgent`: one non-streaming MAF call, structured output `DeckNarrative`, no tools.
  - `DeckNarrativeVerifier`: rejects a narrative with a number not in the request, text over
    its length, or a section not in the outline (ADR 0014).
  - `FallbackNarrative`: fixed sentences per section that read figures from the outline.
  - `DeckTheme`: builds master, theme and three layouts in code (16:9, colours from the design
    system, Source Sans 3, footer "ReqMapper" wordmark and slide number).
  - `PptxDeckRenderer`: outline + narrative → bytes, one method per slide kind.
  - `DeckGenerator : IDeckGenerator`: plan → agent → verify (or fallback) → render.
  - `AddReqMapperPresentation()`: registers `IDeckGenerator` (`AddSingleton`, last wins), the
    planner, renderer and the agent under `AgentNames.Presentation`.
- **Application** `Services/Plans/ExportPlanDeckHandler`: validates tone, loads the version,
  reuses `PlanVersionPresenter.ViewAsync` (same figures as the plan view, unfiltered), blueprint
  via `IPlanningRunRepository.FindBlueprintAsync`, risks via the existing risk read model,
  project name; maps to `DeckRequest` (`Helpers/Plans/DeckRequestMapper`), names the file
  (`Helpers/Plans/DeckFileName`), calls the facade. Errors in `PlanVersionErrors`.
- **Infrastructure**: `Agents/Presentation/DeckExportNotInstalled` (null object returning
  `NotInstalled`, registered with `TryAddSingleton` so the add-on wins in any order);
  `AddInfrastructure` calls `AddReqMapperPresentation()` and binds the Presentation agent's
  `IChatClient` like the other agents.
- **Api**: `GET .../deck` in `PlanVersionEndpoints` (§3.3); translation only.
- **src/web**: labelled `rm-overflow-menu` in the version row; `downloadDeck` in
  `plan-api.service.ts`; `DeckExportFlow` (page-scoped, signals) holding busy, error, notice;
  file save through a small `core/` `FileDownload` service (object URL + anchor), testable.

Patterns: Facade + outcome enum (ADR 0023, as `IRiskReviewer`); Null Object for the missing add-on.

## 3. Contracts

### 3.1 Library (Agents.Abstractions, namespace `ReqMapper.Agents.Abstractions.Presentation`)

```csharp
public interface IDeckGenerator {
    Task<DeckResult> GenerateAsync(DeckRequest request, CancellationToken cancellationToken);
}
public enum DeckTone { Executive, Technical }
public enum DeckOutcome { Created, NotInstalled }
public enum DeckNarrativeSource { Agent, Fallback }
public enum DeckFallbackReason { None, LlmNotConfigured, LlmUnavailable, InvalidModelResponse, FiguresRejected }
public sealed record DeckResult(DeckOutcome Outcome, byte[]? Content,
    DeckNarrativeSource NarrativeSource, DeckFallbackReason FallbackReason);

public sealed record DeckRequest(string ProjectName, int VersionNumber, DateTimeOffset VersionCreatedAt,
    DeckTone Tone, decimal ProjectWeeks, DeckTotals Totals, DeckPolicy Policy,
    IReadOnlyList<DeckStackChoice> Stack, IReadOnlyList<DeckEpic> Epics,
    IReadOnlyList<DeckMember> Members, IReadOnlyList<DeckSkillGap> SkillGaps,
    IReadOnlyList<DeckRisk> Risks);
public sealed record DeckTotals(int EpicCount, int StoryCount, int TaskCount, decimal EstimatedHours,
    decimal AssignedHours, decimal UnassignedHours, decimal SkillGapHours, int SkillGapTaskCount);
public sealed record DeckPolicy(decimal CapacityCeiling, decimal MinimumSplitHours, decimal MaxTaskHours);
public sealed record DeckStackChoice(string Layer, string Technology, string Origin, bool PotentialGap,
    string Rationale, IReadOnlyList<DeckEvidence> Evidence);
public sealed record DeckEvidence(string Quote, string DocumentName, string Location);
public sealed record DeckEpic(string Title, decimal EstimatedHours, IReadOnlyList<DeckTask> Tasks);
public sealed record DeckTask(string Title, string SkillName, decimal EstimatedHours,
    IReadOnlyList<DeckAssignment> Assignments, string? UnassignedReason);
public sealed record DeckAssignment(string MemberName, decimal Hours);
public sealed record DeckMember(string Name, decimal AvailableHours, decimal AssignedHours, decimal? UtilisationPercent);
public sealed record DeckSkillGap(string SkillName, int TaskCount, decimal Hours, string Recommendation);
public sealed record DeckRisk(string Kind, string Subject, string Recommendation);
```

`DeckSkillGap` groups unassignable findings by skill; `DeckRisk` lists overloaded, bus-factor and
bottleneck findings (`Kind` = their names). All values are copied, never computed, by the mapper
from `PlanVersionResponse`, `BlueprintResponse` and `PlanRisksResponse`.
Internal narrative: `DeckNarrative(string Summary, IReadOnlyList<DeckSectionText> Sections)`,
`DeckSectionText(string Section, string Text)`; Summary ≤ 600 chars, each Text ≤ 300.

### 3.2 Application

`ExportPlanDeckHandler.HandleAsync(ExportPlanDeckRequest(Guid ProjectId, Guid VersionId, string? Tone), ct)`
→ `Result<PlanDeckFile>`; `PlanDeckFile(byte[] Content, string FileName, string NarrativeSource)`.
Errors: `PlanVersionErrors.DeckToneInvalid` (Validation, target `tone`, "Tone must be executive or
technical."), existing `ProjectErrors.ProjectNotFound` / `PlanVersionErrors.VersionNotFound`
(NotFound), new `PlanVersionErrors.DeckExportNotAvailable` (Unavailable, code
`Plans.DeckExportNotAvailable`). Tone parse is case-insensitive, names only (no numbers).

**File name**: `<slug>-v<VersionNumber>-<tone>.pptx`; slug = project name lowercased
(invariant), runs of characters outside `a-z0-9` → one `-`, trimmed of `-`, cut to 60
characters; empty slug → `plan`. "Harbourview Library", v3, Executive →
`harbourview-library-v3-executive.pptx`.

### 3.3 Endpoint

`GET /api/projects/{projectId:guid}/plan-versions/{versionId:guid}/deck?tone=executive|technical`

- 200: body = deck; `Content-Type: application/vnd.openxmlformats-officedocument.presentationml.presentation`;
  `Content-Disposition: attachment; filename=...; filename*=UTF-8''...`;
  header `ReqMapper-Deck-Narrative: Agent|Fallback` (the fallback signal; also in
  `Access-Control-Expose-Headers` for non-proxied hosts).
- 400 ProblemDetails: tone missing or unknown (`errors.tone`).
- 404 ProblemDetails: unknown project or version.
- 503 ProblemDetails, `code` `Plans.DeckExportNotAvailable`: add-on not registered.

### 3.4 Slide plan (DeckPlanner, constants in `DeckLimits`)

| Executive (cap 12) | Technical (cap 40) |
|---|---|
| Title (project, version, date) | Title |
| Executive summary (narrative + 4 figures) | Tech blueprint: 2 choices/slide, origin tag text, Potential gap, first evidence quote with document and location |
| Tech stack at a glance: Mandated vs proposed columns | Epic/task breakdown: 10 task rows/slide (task, skill, hours, assignee) |
| Timeline and effort: weeks, estimated, assigned, unassigned, gap hours | Assignments: one slide per member (tasks, hours), 10 rows/slide |
| Team utilisation: 12 members/slide | Utilisation: 12 members/slide |
| Top risks and skill gaps: 5 gaps + 5 risks max | Skill gaps: 10/slide |
| Decisions needed: one per gap recommendation | Risks: 10/slide |
| | Assumptions: policy (ceiling, split, max task hours), project weeks, version date |

Rules: a section with no rows is left out (AC5; Decisions needed too). Title, Timeline (Exec) or
Breakdown (Tech) and Utilisation are always present, so the minimum is 3. Over the cap, remove one
page from the section with the most pages (ties: the later section) until it fits; that section's
last page ends with "N more <rows> — see the app for the full list" (AC3). Percent and hours are
shown with the plan view's formatting (`decimal`, invariant, hours `0.#`, percent whole number).

## 4. Flow

1. Menu pick → `DeckExportFlow.export(tone)` → `GET .../deck?tone=`.
2. Handler: parse tone → load project and version (404) → presenter + blueprint + risks →
   `DeckRequest` → `IDeckGenerator.GenerateAsync`.
3. Generator: `DeckPlanner.Plan` → `PresentationAgent` (LLM) → verifier → render with the agent
   narrative, or `FallbackNarrative` with the reason → `DeckResult(Created, …)`.
4. Endpoint: `TypedResults.File` + narrative header. UI saves the blob, shows toast or notice.

Failure: no LLM configured → reason `LlmNotConfigured`, fallback text, 200 + `Fallback`, UI notice
(AC7). Add-on missing → `NotInstalled` → 503 → alert (AC10).

## 5. UX

Web screen, states, keyboard and copy: [docs/ux/presentation-deck.md](../ux/presentation-deck.md)
(new). [Design system](../ux/design-system.md) updated: *Menu button* pattern, *Inline alert*
warning kind, `download` icon; no new tokens.

Slide design (not a web screen): white `--color-surface` slides, title 28 pt semibold
`--color-text` (#1A1530), body 16-18 pt, muted `--color-text-muted` (#57536B, 7.3:1), primary
accent rule `--color-primary` (#7C3AED, 5.7:1). Origin tags and gaps are text ("Mandated",
"Potential gap") with the gap colour `--color-status-gap` on its surface (#9A3412 on #FFEDD5),
never colour alone. Footer: "ReqMapper" 10 pt muted, left; slide number right. Table header
row semibold on `--color-background`, 1 px `--color-border` lines.

## 6. Tests

- **Agents.Presentation.Tests** (new project): `DeckPlanner` sections per tone, order, omission
  of empty risks/gaps/decisions, page splits at exactly 10/11 rows, both caps with the summary
  line, minimum 3; `DeckNarrativeVerifier` accepts request numbers, rejects a changed or new
  number, over-long text, unknown section; `DeckGenerator` with the fake `IChatClient`
  (`test-agents-with-fake-llm`): valid narrative → `Agent`; throw → `LlmUnavailable`; bad JSON →
  `InvalidModelResponse`; altered figure → `FiguresRejected`; each still returns a deck;
  `PptxDeckRenderer`: `OpenXmlValidator` reports no errors, slide count equals the outline,
  figures appear verbatim (AC4).
- **Application.Tests**: tone missing/unknown → Validation; unknown project/version → NotFound;
  `NotInstalled` → `DeckExportNotAvailable`; mapper copies totals, utilisation and gaps from the
  presented version unchanged (AC4); `DeckFileName` cases (spaces, accents, symbols, empty, long).
- **Api.IntegrationTests**: extend `SampleScenarioTests` (fake LLM, no live model): Harbourview
  exports both tones → names, content type, valid decks, different counts, section titles in
  order (AC1, AC2); Northmere Technical > Harbourview Technical, all within limits (AC3);
  Ledgerline decks contain "Go" on the gap slides (AC6); host with no LLM → `Fallback` header
  (AC7); 404 and 400 ProblemDetails (AC8); a host built without `AddReqMapperPresentation` →
  503 (AC10). A test helper `DeckReader` (in `tests/ReqMapper.Testing.Documents`) reads slide
  titles and text.
- **ArchitectureTests**: OpenXml rule per ADR 0051; Presentation references no App, EF Core or
  ASP.NET Core (AC10).
- **Web (Vitest)**: overflow menu labelled trigger, `busy`, `disabled` with hint, keys;
  `plan-api.service` blob + headers; `DeckExportFlow` busy → done/notice/error mapping; page:
  trigger disabled with no version, toast vs notice, alert text (AC9).

## 7. Work breakdown (one developer brief, in order; each step ships its tests)

1. [developer · write-backend-tests] ArchitectureTests: OpenXml rule (ADR 0051) and package
   reference in `ReqMapper.Agents.Presentation.csproj`.
2. [developer · author-maf-skill] Abstractions contract (§3.1); `DeckPlanner`, `DeckLimits`,
   `FallbackNarrative`, `DeckTheme`, `PptxDeckRenderer`; new test project. ADR 0051 overrides
   the skill's fixed-template details.
3. [developer · write-agent-prompt, test-agents-with-fake-llm] `SKILL.md`, `PresentationAgent`,
   `DeckNarrativeVerifier`, `DeckGenerator`, `AddReqMapperPresentation`.
4. [developer · add-use-case] `ExportPlanDeckHandler`, `DeckRequestMapper`, `DeckFileName`, errors.
5. [developer · configure-llm-provider] Infrastructure null object and registrations.
6. [developer · add-api-endpoint] endpoint, header, integration tests (`DeckReader`).
7. [developer · build-ui-component] overflow menu labelled trigger, `download` icon.
8. [developer · add-angular-feature, write-frontend-tests] API method, `FileDownload`,
   `DeckExportFlow`, page wiring, inline notice.
9. [developer · update-codebase-tour] `docs/architecture.md` (solid Infrastructure →
   Presentation edge, deck export no longer "planned"), `docs/codebase-tour.md`, add-on
   `README.md`, roadmap Day 10.

## 8. Risks and open questions

- **Template in code, not a `.pptx` file** (ADR 0051): departs from the backlog wording;
  confirm at gate 1.
- Source Sans 3 is named, not embedded; machines without it show a substitute sans-serif.
- **Remaining limit of the narrative check**: The verifier checks every figure against the slides of the section the text sits on, and rejects spelled-out numbers. It cannot check meaning: a figure that is valid in its section can still be given the wrong wording (for example the assigned hours described as remaining hours). The fixed-wording fallback and the slides themselves stay correct.
- Each export makes one LLM call (no caching); a slow model delays the download.
- devex-engineer follow-up: update `.claude/skills/author-maf-skill/SKILL.md` and the
  third-party row in `.claude/rules/architecture.md` to match ADR 0051.

## 9. ADRs written

- [0051 Deck rendering with Open XML in the Presentation add-on](../adr/0051-deck-rendering-with-openxml-in-the-presentation-add-on.md) (Proposed)
