# 0038. An Application.Contracts project, and Application grouped by category, then feature

- **Status:** Accepted
- **Date:** 2026-12-02
- **Supersedes in part:** [0001](0001-clean-architecture.md) (feature folders inside Application),
  [0005](0005-minimal-apis-and-explicit-use-cases.md) (the use-case folder `Application/<Feature>/<UseCase>/`)

## Context

Infrastructure references the whole `PlanForge.Application` project. It only needs the ports it implements
and the records that pass through them, but the compiler also lets it call any handler. Four
hosted services already do this: `IngestionWorker`, `IngestionRecoveryService`, `PlanningJobWorker` and
`PlanningRecoveryService`. Nothing stops the next adapter from calling a use case by accident.

Inside Application, ports, handlers, DTOs and support classes are mixed in one folder per feature,
and most use cases have their own subfolder with one or two files. A newcomer cannot see at a glance
which types form the boundary and which are use cases.

## Decision

1. **New project `PlanForge.Application.Contracts`** (`src/App/PlanForge.Application.Contracts`).
   It references Domain and Agents.Abstractions, and no packages. It is grouped by category, then
   feature, and each type sits in exactly one category:
   - `Repositories/<Feature>/`: the `I*Repository` ports, the `*Store` ports backed by the
     database (`IDocumentChunkStore`), and types a repository method returns
     (`IConfirmedGroupsChange`, the database lock `ISkillAliasGroupRepository` hands out);
   - `Services/<Feature>/`: every other outbound port Infrastructure implements: file I/O
     (`IDocumentFileStore`, a store on disk, not a repository), text extraction, job schedulers,
     progress feeds and publishers, `ICurrentUser`, `ILlmEndpointStatusReader`,
     `IIngestionCancellation`;
   - `Handlers/<Feature>/`: the inbound ports described in point 3;
   - `Models/<Feature>/`: the records that cross the boundary (jobs, progress items, settings built
     from configuration, extraction records, the commands of the inbound ports).

   Namespaces follow folders: `PlanForge.Application.Contracts.<Category>.<Feature>`.

   **Naming.** The consumer owns the contracts: Application declares what it needs, and
   Infrastructure fulfils it. This matches `PlanForge.Agents.Abstractions`, where the agents library
   owns the ports its host implements. The name also shows the dependency direction: Infrastructure
   points inward at an Application project.
2. **References.** Application references Contracts. Infrastructure references Contracts, Domain and
   the agents library, and **not** Application. The Api references Application, Infrastructure and
   Contracts, and still only `PlanForge.Domain.Results` from the Domain (ADR 0021). Contracts
   references no EF Core, Npgsql, ASP.NET Core or Microsoft.Extensions.AI provider package.
3. **Inbound (driving) ports for host-driven use cases.** Each handler that a hosted service calls
   implements a one-method interface in Contracts `Handlers/<Feature>/` (`IRunPlanningJobHandler`, and five more). The
   method has the same signature as the handler. Application's DI registers the handler under the
   interface. The hosted services stay in Infrastructure and resolve the interface. All other handlers
   stay concrete classes that the Api calls directly. ADR 0005's "no mediator" rule still holds.
4. **Application layout: category first, then feature.**
   - `Services/<Feature>/`, flat: the handlers, with their validators and log classes.
   - `Models/<Feature>/`: commands, queries, requests, responses and mappings that are not contracts.
   - `Helpers/<Feature>/`: logic that is not a use case, such as the document chunker
     (`Helpers/Documents/Chunking/`), presenters and lookups. One nested level is allowed.
   - Root: only `DependencyInjection.cs` and `AssemblyReference.cs`.
   - Features: Documents, Integrations, Ownership, Planning, Plans, Progress, Projects, ResourcePool,
     SkillAliases.
5. **A bounded departure from `.claude/rules/no-shortcuts.md`.** That rule bans `Helper` dumping
   grounds. The user chose the folder name `Helpers`. It is allowed only as `Helpers/<Feature>/`, and only in
   `PlanForge.Application`. Classes inside are named for what they do (`StructureAwareChunker`,
   `PlanningRunPresenter`), never `*Helper`. Each has one responsibility, and there is no shared
   grab-bag class. The class-name rule in `.claude/rules/csharp.md` is unchanged.
6. **Tests follow the layout.** `PlanForge.Application.Tests` mirrors `Services/` and `Helpers/`.
   A new `tests/PlanForge.Application.Contracts.Tests` holds the tests of Contracts types that have
   logic (today: `ChunkingSettings`).
7. **A link-only exception for accepted docs.** Accepted ADRs are edited only to mark them
   superseded. This change moves files that accepted ADR 0021 and ADR 0024 (and
   `docs/plans/day1-foundation.md`) link to. We fix those relative links to the new paths and change
   no other text, so the documentation rule "every relative link must resolve" holds. The decisions in
   those ADRs are unchanged.

## Alternatives considered

- **Name it `PlanForge.Infrastructure.Contracts`** (named after the implementer). It tells a reader
  what Infrastructure must provide, but Application would then reference a project whose name starts
  with `PlanForge.Infrastructure`, which looks like an outward dependency. Considered and rejected by
  the user.
- **Move the four hosted services to the Api.** This removes the need for inbound ports. It was rejected
  because the workers use Domain IDs (`DocumentId`, `PlanningRunId`), which ADR 0021 forbids in the Api.
  They also catch `DbUpdateConcurrencyException`, and the Api may use no EF Core types. And they
  need Infrastructure internals (`JobCurrentUser`, channel readers, recovery queries).
- **One grouped runner port per worker** (for example `IIngestionJobRunner` with process and fail).
  Fewer interfaces, but each call would build the dependencies of handlers it does not use. It also
  adds a class that only forwards calls.
- **Keep one Application project and enforce the folders by convention.** This needs no new project, but
  Infrastructure could still call any use case, which is the problem we want the compiler to prevent.
- **Put the boundary records in the Domain.** They are application concerns (jobs, progress views,
  settings from configuration), not domain rules, and the user keeps the Domain unchanged.

## Consequences

### Positive

- The compiler stops Infrastructure from calling use cases. Only the six inbound ports are reachable.
- A newcomer finds the boundary in one project, and finds use cases, models and support logic under
  three fixed roots.
- The use-case folders with one file go away.

### Negative

- One more source project and one more test project.
- A large rename: most Application files change namespace, and links to them in docs break.
  Accepted ADRs 0021 and 0024 link to moved files; point 7 fixes those links only.
- `PlanningRunResponse` is a client view, yet it lives in Contracts because the planning progress port
  carries it.
- `PlanForge.Application.Contracts` sits under the `PlanForge.Application` namespace, and both
  projects have `Services.<Feature>` and `Models.<Feature>` namespaces. A partial `using` such as
  `Services.Planning` resolves to the nearer one and silently picks the wrong project, so `using`
  directives must name the namespace in full. No short type name collides: Contracts `Services`
  holds only `I*` interfaces, Application `Services` holds classes.
- Dependency checks must compare the exact assembly name `PlanForge.Application`, because Contracts
  shares that prefix.

### Enforcement

`tests/PlanForge.ArchitectureTests`:

- `DependencyRuleTests` gets the new allow-list. Infrastructure → Application is forbidden, checked in
  the assembly and in the csproj by exact name. Infrastructure may reference Application.Contracts.
- Contracts must not reference EF Core (`Microsoft.EntityFrameworkCore*`), `Npgsql*`, ASP.NET Core
  (`Microsoft.AspNetCore*`) or Microsoft.Extensions.AI provider packages (`Microsoft.Extensions.AI`,
  `Microsoft.Extensions.AI.OpenAI`, `OpenAI`), checked in the csproj, and must use no types from
  those namespaces, checked in the assembly.
- Layout tests require Application files to sit under `Services|Models|Helpers/<Feature>/` and
  Contracts files under `Repositories|Services|Handlers|Models/<Feature>/`
  (`Contracts_files_live_under_Repositories_Services_Handlers_or_Models`). Types under Contracts
  `Repositories/` are named `I*Repository` or `I*Store`, or are returned by a method of an
  `I*Repository` (checked by reflection, so no name list to maintain); types under `Handlers/` are
  `I*Handler`. Only the listed root files are allowed.
- A test checks that each namespace matches its folder.

Rules and skills (`.claude/rules/architecture.md`, `no-shortcuts.md`, `add-use-case`,
`add-api-endpoint`, `add-persistence`, `write-backend-tests`) are updated in the same change; see
[the plan](../plans/application-contracts-structure.md).
