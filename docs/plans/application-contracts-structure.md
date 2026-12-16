# Plan: Application contracts boundary and category-first layout

Decision record: [ADR 0038](../adr/0038-application-contracts-project-and-category-feature-layout.md).
Structural refactor only: no new packages, no behaviour change, `src/Agents/**` and `PlanForge.Domain` untouched.

## 1. Goal and acceptance criteria

Infrastructure should depend on what it implements, not on the use cases; today it can call any
handler. We move ports and boundary types into a new `PlanForge.Application.Contracts` project and
regroup both projects by category, then feature.

- `PlanForge.Infrastructure.csproj` has no `ProjectReference` to Application. Application and Infrastructure reference Contracts.
- Architecture tests fail the build when Infrastructure references Application, Contracts references an infrastructure package, or an Application or Contracts file sits outside the allowed folders.
- Existing tests pass with only namespace and location changes; test projects mirror the new layout.
- Namespaces follow folders. No warning is suppressed.
- ADR 0038 supersedes ADR 0001 and ADR 0005 in part. §6 lists the doc, rule and skill updates, each with an owner.

## 2. Design

| Project | Change |
|---|---|
| `PlanForge.Application.Contracts` (new, `src/App/`) | Outbound ports Infrastructure implements, inbound ports Infrastructure drives, and the records that cross the boundary. References Domain and Agents.Abstractions, no packages. |
| `PlanForge.Application` | References Contracts. Regrouped as `Services/`, `Models/`, `Helpers/<Feature>/`. DI registers the six host-driven handlers under their inbound port. |
| `PlanForge.Infrastructure` | Application reference replaced by Contracts. The four hosted services resolve inbound ports. `ProgressHub<TKey,TItem>` moves in from Application. |
| `PlanForge.Api` | Still references Application and Infrastructure; also references Contracts for types such as `PlanningRunResponse`. |

**Pattern: inbound (driving) port.** Each handler the four ingestion and planning hosted services call
gets a one-method interface in Contracts with its current signature. The workers stay in
Infrastructure: they need `JobCurrentUser`, channel readers, recovery queries and
`DbUpdateConcurrencyException`. Api-only handlers stay concrete (ADR 0005).

## 3. Contracts

### 3.1 Contracts tree (namespace = `PlanForge.Application.Contracts.<Category>.<Feature>`)

Each type sits in exactly one category:

- **Repositories**: database-backed ports: `I*Repository`, `I*Store` (`IDocumentChunkStore` saves
  `DocumentChunk` rows), and types a repository method returns (`IConfirmedGroupsChange`, the lock
  `ISkillAliasGroupRepository` returns, implemented in `Infrastructure/Persistence/`).
- **Services**: every other outbound port. `IDocumentFileStore` reads and writes files on disk, not
  rows, so it is here despite its name.
- **Handlers**: the six inbound ports. **Models**: boundary records, including their commands.

```
PlanForge.Application.Contracts/
  AssemblyReference.cs
  Repositories/
    Documents/    IRequirementsDocumentRepository, IDocumentChunkStore
    Planning/     IPlanningRunRepository
    Plans/        IPlanVersionRepository
    Projects/     IProjectRepository
    ResourcePool/ ITeamMemberRepository
    SkillAliases/ ISkillAliasGroupRepository, IConfirmedGroupsChange
  Services/
    Documents/    IDocumentFileStore, IDocumentTextExtractor, IIngestionCancellation,
                  IIngestionJobScheduler, IIngestionProgressFeed, IIngestionProgressPublisher
    Integrations/ ILlmEndpointStatusReader
    Ownership/    ICurrentUser
    Planning/     IPlanningJobScheduler, IPlanningProgressFeed, IPlanningProgressPublisher
  Handlers/
    Documents/    IProcessRequirementsDocumentHandler, IFailUnprocessedDocumentHandler,
                  IRecoverInterruptedDocumentHandler
    Planning/     IRunPlanningJobHandler, IFailPlanningRunHandler,
                  IRecoverInterruptedPlanningRunHandler
  Models/
    Documents/    IngestionJob, DocumentProgress, ExtractedLine, ExtractedPart, ExtractionCandidate,
                  ContentSignature, PackageLimits, ChunkingSettings, LimitedReadStream,
                  ProcessRequirementsDocumentCommand, FailUnprocessedDocumentCommand,
                  RecoverInterruptedDocumentCommand
    Integrations/ LlmProbeSnapshot, LlmProbeState, LlmProbeFailureKind, LlmEndpointProbeResult,
                  LlmEndpointReachability
    Planning/     PlanningJob, PlanningJobKind, PlanningRunRef, StoredBlueprint, PlanningRunResponse,
                  PlanningFailureResponse, PlanningRunSettings, RunPlanningJobCommand,
                  FailPlanningRunCommand, RecoverInterruptedPlanningRunCommand
    Plans/        PlanContent, StoredPlanVersion
    Progress/     ProgressSubscription
    Projects/     ProjectListing
```

A feature folder exists only where it has types. `LimitedReadStream` (used by `OfficePackageInspector`
and four Infrastructure extractors) is in `Models/Documents` (D1). `PlanningRunResponse` stays in
Contracts because the planning progress port carries it (D4).

### 3.2 Inbound ports

Each port has one method and returns what the handler returns today:

```csharp
public interface IRunPlanningJobHandler
{
    Task<Result> HandleAsync(RunPlanningJobCommand command, CancellationToken cancellationToken);
}
```

The other five match. Register with `services.AddScoped<IRunPlanningJobHandler, RunPlanningJobHandler>();`
and drop the concrete registration once unused.

### 3.3 Application tree (namespace = `PlanForge.Application.<Category>.<Feature>`)

```
PlanForge.Application/
  AssemblyReference.cs, DependencyInjection.cs
  Services/            (flat: handlers, their validators and log classes)
    Documents/ Integrations/ Planning/ Plans/ Projects/ ResourcePool/ SkillAliases/
  Models/              (commands, queries, requests, responses, *Mappings that are not contracts)
    Documents/ Integrations/ Planning/ Plans/ Projects/ ResourcePool/ SkillAliases/
  Helpers/             (non-use-case logic, may nest one level)
    Documents/         ChunkWriter, ContentSniffer, DocumentContentInspector, OfficePackageInspector,
                       DocumentExtractorSelector, DocumentLookup
      Chunking/        StructureAwareChunker, PieceSplitter, HeadingTrail, TextLine, ChunkBuffer,
                       ChunkDraft, SectionMark
    Planning/          PlanningRunPresenter, PlanningRunLookup
    Plans/             PlanVersionPresenter
    Projects/          ProjectLookup
    ResourcePool/      TeamMemberLookup
    SkillAliases/      PoolSkillNames, SkillAliasGroupLookup, SuggestionScreen
```

- `Services/<Feature>/` also holds `IngestionLog`, `PlanningLog` and the validators.
- `Models/<Feature>/` also holds `BlueprintSwapInput`, `PoolSkill`, `PoolSkillsResponse` and the `LlmEndpointStatus*` records.
- `DocumentProgress.ToEvent()` becomes an extension in `Models/Documents/DocumentMappings`, so
  `DocumentProgress` can move to Contracts; call sites are unchanged.
- Ownership and Progress lose their Application folder; the feature list keeps them.
- `ProgressHub<TKey,TItem>` moves to `Infrastructure/Progress/`, its only users.

### 3.4 Where each Infrastructure `using PlanForge.Application.*` lands

`C.` = `PlanForge.Application.Contracts`.

| Old namespace | New namespace(s) |
|---|---|
| `.Documents` | `C.Repositories.Documents`, `C.Services.Documents`, `C.Models.Documents` |
| `.Documents.Chunking` (`ChunkingSettings` in DI) | `C.Models.Documents` |
| `.Documents.ProcessRequirementsDocument`, `.FailUnprocessedDocument`, `.RecoverInterruptedDocument` | `C.Handlers.Documents`, `C.Models.Documents` |
| `.Integrations` | `C.Services.Integrations`, `C.Models.Integrations` |
| `.Ownership` | `C.Services.Ownership` |
| `.Planning` | `C.Repositories.Planning`, `C.Services.Planning`, `C.Models.Planning` |
| `.Planning.RunPlanningJob`, `.FailPlanningRun`, `.RecoverInterruptedPlanningRun` | `C.Handlers.Planning`, `C.Models.Planning` |
| `.Plans` | `C.Repositories.Plans`, `C.Models.Plans` |
| `.Progress` (`ProgressHub`, `ProgressSubscription`) | `PlanForge.Infrastructure.Progress`, `C.Models.Progress` |
| `.Projects` | `C.Repositories.Projects`, `C.Models.Projects` |
| `.ResourcePool` | `C.Repositories.ResourcePool` |
| `.SkillAliases` | `C.Repositories.SkillAliases` |

**Write every `using` in full.** Both projects have `Services.<Feature>` and `Models.<Feature>`, and
Contracts sits under `PlanForge.Application`, so a partial `using Services.Planning;` resolves to the
nearer project. No short type name collides (Contracts `Services` holds only `I*` interfaces).

## 4. Flow

Normal: `PlanningJobWorker` reads a `PlanningJob`, creates a scope, calls
`JobCurrentUser.Assign(job.OwnerId)`, resolves `IRunPlanningJobHandler` and calls
`HandleAsync(new RunPlanningJobCommand(...))`. The handler runs as today.

Failure: `PlanningRecoveryService` resolves `IRecoverInterruptedPlanningRunHandler`, or
`IFailPlanningRunHandler` once the resume limit is reached; the client sees `PlanningRunResponse.Failure`.
Only the resolved type changes; hosted service order (ADR 0026) is unchanged.

## 5. Tests

- **Architecture (test-engineer):**
  - `Infrastructure_project_does_not_reference_Application`: csproj and assembly references,
    by exact name, because `PlanForge.Application.Contracts` shares the prefix.
  - `Application_contracts_reference_no_infrastructure_packages`: no `PackageReference` to, and no
    types from, the packages listed in ADR 0038 "Enforcement" (EF Core, Npgsql, ASP.NET Core, AI providers).
  - `Application_files_live_under_Services_Models_or_Helpers`: every `.cs` file is under
    `Services|Models|Helpers/<KnownFeature>/`, or is `AssemblyReference.cs` / `DependencyInjection.cs`;
    `Services` and `Models` have no deeper folder; `Helpers` allows one more level.
  - `Contracts_files_live_under_Repositories_Services_Handlers_or_Models`: every `.cs` file is under
    `Repositories|Services|Handlers|Models/<KnownFeature>/` with no deeper folder, or is
    `AssemblyReference.cs`. `Handlers/` types are `I*Handler`.
  - `Repositories_folder_holds_only_repository_ports` (reflection): each type under
    `Contracts.Repositories.*` is named `I*Repository` or `I*Store`, or is the return type (or
    `Task<T>` result) of a method on an `I*Repository` in the assembly. This admits
    `IConfirmedGroupsChange` by the reason it belongs there, without a name list to maintain.
  - `Namespaces_follow_folders` (Application and Contracts). One shared known-feature constant.
- **Dependency allow-list (backend-dev, steps 1–2):** Contracts: Domain, Agents.Abstractions.
  Application and Api: add Contracts. Infrastructure: Application replaced by Contracts. Add
  Contracts to `Layers` and `Layers.All` so the convention tests cover it.
- **Moved tests:** `Application.Tests` mirrors `Services/` and `Helpers/<Feature>/`. New
  `tests/PlanForge.Application.Contracts.Tests` holds `ChunkingSettingsTests` (D2).
  `Infrastructure.Tests` keeps its Application reference: its test hosts wire real handlers.
- **New code:** `ApplicationRegistrationTests` checks each inbound port resolves to its handler.

## 6. Work breakdown

Each backend-dev step ends with `dotnet build` and `dotnet test` green.

| # | Owner · skill | Step |
|---|---|---|
| 1 | backend-dev · add-persistence | Create `src/App/PlanForge.Application.Contracts` (csproj, `AssemblyReference`), add to `PlanForge.slnx`. Move the `Repositories/`, `Services/` and `Models/` types of §3.1 except the six commands. Move `ProgressHub` and `ToEvent` (§3.3). Application and Infrastructure reference Contracts. Fix usings (full names, §3.4), allow-list and `Layers`. |
| 2 | backend-dev · add-use-case | Move the six commands to `Models/<Feature>/`, add the inbound ports in `Handlers/<Feature>/`; handlers implement them, `AddApplication` registers them, hosted services resolve them. Remove Infrastructure's Application `ProjectReference`; update the allow-list. Add the registration test. |
| 3 | backend-dev · add-use-case | Regroup Application into `Services/Models/Helpers/<Feature>/` (§3.3), flatten use-case folders, fix namespaces and usings in Api, DI and tests. |
| 4 | backend-dev · add-use-case | Mirror the layout in `PlanForge.Application.Tests`; create `tests/PlanForge.Application.Contracts.Tests` with `ChunkingSettingsTests`, add it to `PlanForge.slnx`. |
| 5 | test-engineer · write-backend-tests | The architecture tests in §5. |
| 6 | devex-engineer · trim-context | Update `.claude/rules/architecture.md` (diagram, table, "What goes where" with the §3.1 categories, Contracts package rule), `no-shortcuts.md` line 13 (below), skills `add-use-case`, `add-api-endpoint`, `add-persistence` (port locations), `write-backend-tests` (Contracts.Tests row). |
| 7 | solution-architect | Update `docs/architecture.md`: project diagram, rules text, worker paragraph. |
| 8 | docs-sync · update-codebase-tour, update-adr-index | Fix Application links in `docs/codebase-tour.md`. Link-only exception (D3, recorded in ADR 0038): fix the moved-file links in ADR 0021 (line 15), ADR 0024 (line 31) and `docs/plans/day1-foundation.md` (line 357); change no other text. On acceptance, set 0038 Accepted; mark 0001 and 0005 "Superseded in part by 0038". |

New wording for `no-shortcuts.md` line 13:

> Create "God" classes, `Util`/`Manager`/`Common` dumping grounds, or service locators.
> `Helpers/<Feature>/` folders are allowed in `PlanForge.Application` only (ADR 0038); each class
> inside is named for what it does (never `*Helper`) and has one responsibility.

## 7. Risks and decisions

Risks:

- **Large rename diff.** Steps 1–4 touch most Application files; each is one commit of moves plus usings.
- **Broken doc links.** Fixed in step 8 (tour, ADRs 0021 and 0024, day-1 plan).
- **Namespace confusion** between the two `Services`/`Models` sides; see §3.4.

Decisions (gate 1, user chose the recommended option each time):

- **D1.** `LimitedReadStream` goes in `Contracts/Models/Documents`.
- **D2.** New `tests/PlanForge.Application.Contracts.Tests` holds `ChunkingSettingsTests`.
- **D3.** Links to moved files in accepted ADRs 0021 and 0024 and in `day1-foundation.md` are fixed
  as a link-only exception (docs-sync, step 8), noted in ADR 0038.
- **D4.** `PlanningRunResponse` stays in `Contracts/Models/Planning`.
- **D5.** Six inbound handler interfaces in `Contracts/Handlers/<Feature>/`; workers stay in Infrastructure.
- **D6.** `IConfirmedGroupsChange` moves to `Contracts/Repositories/SkillAliases`; the layout test
  admits types a repository returns (§5).

## 8. ADRs

- New: [0038](../adr/0038-application-contracts-project-and-category-feature-layout.md), Accepted.
  It supersedes the feature-folder rule of ADR 0001 and the use-case folder location of ADR 0005.
