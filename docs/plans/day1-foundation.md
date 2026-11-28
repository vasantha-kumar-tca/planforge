# Plan: Day 1 Foundation (team members, ownership seam, LLM endpoints)

- **Status**: Approved at gate 1 (2026-11-27)
- **Date**: 2026-11-27
- **Branch**: `feat/day1-foundation`
- **Requirements**: [blueprint](../product/blueprint.md) FR-1, FR-16, NFR-6, NFR-7, NFR-8,
  planning policy (default and maximum weekly capacity), roadmap Day 1
- **Decisions relied on**: ADR [0001](../adr/0001-clean-architecture.md),
  [0003](../adr/0003-llm-access-through-ichatclient.md),
  [0004](../adr/0004-testing-stack.md), [0005](../adr/0005-minimal-apis-and-explicit-use-cases.md),
  [0006](../adr/0006-strict-build-and-sdk.md),
  [0010](../adr/0010-openai-compatible-endpoints-with-per-agent-models.md),
  [0012](../adr/0012-single-user-v1-with-ownership-seam.md),
  [0013](../adr/0013-confirmed-skill-aliases-for-matching.md); new
  [0017](../adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md) (Accepted),
  [0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md) (Accepted)
- **Revision (2026-11-27, after gate 1)**: the user decided to use **PostgreSQL instead of
  SQLite** (D13). D5, D6, the persistence design, §3.5, §4, §5, step 5 and §7 are revised;
  the step 5 rework list is in §6.
- **Revision 2 (2026-11-27)**: the user approved D13–D15, ADR 0019 and ADR 0018, and decided
  that **weekly hours take at most two decimals** (D16). §2, §3.2, §3.3, §3.6, §5, the step 5
  rework list and §7 are updated.
- **UX**: [resource-pool.md](../ux/resource-pool.md), [design-system.md](../ux/design-system.md)
  (approved at gate 1; contract gaps G1–G3 resolved in D10–D12 below)
- **Packages**: [day1-foundation-packages.md](../dependencies/day1-foundation-packages.md),
  [openai-compatible-client.md](../dependencies/openai-compatible-client.md)

## 1. Goal

A delivery manager keeps the team's members, skills (free text, proficiency 1–5) and weekly
capacity in one Resource Pool screen. The first start shows a realistic sample team. Every
member belongs to an owner, so the data is ready for many users later. On the AI side, the app
reads named OpenAI-compatible endpoints (DeepSeek and Gemini first) and a model chain per agent
from configuration, fails at startup with a precise message when that configuration is wrong,
and checks once, in the background, whether each endpoint answers. The result is in the logs and
on one API route. A developer without keys still gets a working app.

Satisfies acceptance criteria 1–11 of the backlog item (mapped in §5 and §6).

### Decisions taken in this plan (D1–D9 approved at gate 1; D10–D12 settle the UX gaps; D13 and D16 are user decisions after gate 1; D14–D15 follow from D13 and are approved)

| # | Decision | Why |
|---|---|---|
| D1 | **No keys yet → LLM is "not configured", and the app starts.** Checked-in settings hold no endpoints. All of `Llm:Endpoints`, `Llm:Default`, `Llm:Agents` live in user secrets, applied from `docs/setup/llm-user-secrets.example.json`. Empty = not configured (warning log, status `NotConfigured`, no `IChatClient`). Anything present = full ADR 0010 validation, no exceptions. | A clone without keys must run; the rule "every endpoint has a key" must stay strict (AC 9, NFR-7). [ADR 0017](../adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md). |
| D2 | **All team member rules live in the Domain**, once, in `TeamMemberProfile.Create`, which returns every error at once. No separate Application validator for these use cases. | Name, capacity range, proficiency range, at least one skill and the duplicate rule are invariants of a team member; writing them twice (validator + domain) is the drift this codebase avoids. |
| D3 | **`Result`/`ResultError` live in `ReqMapper.Domain/Results/`**, used by Domain and Application, and read by the Api (only this namespace, [ADR 0021](../adr/0021-api-may-use-the-domain-result-types.md)). | The Domain returns `Result` for rule violations (add-domain-model skill) and cannot reference Application. The add-use-case skill's `Application/Common/` location (and the banned name "Common") needs aligning. *Note (2026-11-27, step 2): the planned name `Error` became `ResultError`. `.editorconfig` treats CA1716 as an error and `Error` is a reserved VB keyword; renaming the type keeps the rule intact. For the same reason (CA1000, no static members on generic types) the factories live on the non-generic `Result`.* |
| D4 | **Skill-name key** (the only copy, in `SkillName`, ADR 0013): trim; collapse every run of Unicode whitespace to one space; Unicode NFC; `ToUpperInvariant()`. Symbols are kept (`C#` ≠ `C`, `.NET` ≠ `NET`). The display name is the trimmed, space-collapsed text as typed. | ADR 0013's rule, made exact. NFC makes composed and decomposed accents equal; upper-case avoids CA1308. |
| D5 | **Seed once, when this start applied the first migration** (revised for D13). Before `MigrateAsync`, `DatabaseInitializer` reads `GetAppliedMigrationsAsync()`; an empty result (no `__EFMigrationsHistory` table, or an empty one) means "this start creates the schema". Whether the *database* already existed does not matter: compose creates the empty `reqmapper` database, and `MigrateAsync` creates it when it is missing. After migrating, seed only if that flag is set, `Persistence:SeedSampleTeam` is true (true in `appsettings.Development.json`) and the built-in owner has no members. | Idempotent without a bookkeeping table: from the second start on, migrations are recorded, so nothing is seeded; deleting every member does not bring the samples back. Database existence is no longer a usable signal with a server. |
| D6 | **EF Core migrations with the Npgsql provider**, applied at startup by `DatabaseInitializer` (`MigrateAsync`). Migrations in `Infrastructure/Persistence/Migrations`, generated for PostgreSQL; `Microsoft.EntityFrameworkCore.Design` stays in the Api with `PrivateAssets="all"` (startup project for `dotnet ef`); `dotnet-ef` in the local tool manifest. `dotnet ef migrations add` does not connect to the server. | `EnsureCreated` cannot evolve the schema on Days 2–3. |
| D7 | **The endpoint check is one tiny chat completion per endpoint, once, in the background** (`BackgroundService`), with a configured overall timeout (`Llm:StartupProbe:Timeout`, default 15 s). Results are cached; the status route and `/health` only read the cache. | ADR 0010 and the skill: a probe verifies base URL, key **and** model; cost is a few tokens per endpoint per start; it can never block or fail startup (AC 10). |
| D8 | **`StructuredOutputChatClient` waits for Day 2**, its first caller. `StructuredOutput` is still bound and validated on Day 1, because it is part of the FR-16 endpoint shape. `FallbackChatClient` is built on Day 1, because the per-agent chain is Day 1 scope. | No middleware without a caller. |
| D9 | **`Microsoft.Extensions.AI*` pinned at 10.11.1**, not 11.0.1. | 11.x requires the 11.x runtime abstractions and would break ADR 0006's 10.0.x line; MAF 1.28 needs >= 10.11.0. [Evaluation](../dependencies/day1-foundation-packages.md#the-version-line-microsoftextensionsai-on-1011x-not-110x). |
| D10 | **G1: the proficiency scale comes from the API.** `GET /api/resource-pool/capacity-policy` / `CapacityPolicyResponse` become `GET /api/resource-pool/member-rules` / `TeamMemberRulesResponse`, which adds `minimumProficiency` and `maximumProficiency`, read from `Proficiency.Minimum` / `Maximum`. The form builds its options and hint from these two values; the UI holds no 1 or 5. | The scale is a domain constant that already has one home (`Proficiency`). A second copy in TypeScript is the hard-coded duplicate `no-shortcuts.md` forbids and would drift silently. The screen already loads this response, so it costs no extra request. The old name no longer fits once it carries more than capacity. |
| D11 | **G2: every `errors` key is camelCase in every path segment**, done once in `ResultHttpMapping.ToProblem()` (Api): split `ResultError.Target` on `.`, camel-case the name part of each segment with `JsonNamingPolicy.CamelCase`, keep `[i]` as is (`Skills[1].Proficiency` → `skills[1].proficiency`). Domain validation errors always carry a `Target`; group errors use the collection name (`skills`). The framework's malformed-JSON `400` is not produced by `ToProblem()`: its keys differ (or it has no `errors`), and the UI shows it in the error summary only. | One translation point at the HTTP edge; the Domain keeps C# property names. |
| D12 | **G3: the store appends** a newly added member at the end of the list and replaces an edited member in place; neither re-sorts. The next `load()` returns the server order (name, case-insensitive, then ID). | Sorting on the client would copy the server's ordering rule into TypeScript (two copies that can drift, for example on culture). Appending also makes the new row easy to find in a demo. |
| D13 | **PostgreSQL replaces SQLite (user decision, 2026-11-27).** Dev server from a checked-in `compose.yaml` (`postgres:18`, `127.0.0.1:5432`, named volume, health check), started with `docker compose up -d --wait`; dev-only credentials in `appsettings.Development.json`, none in `appsettings.json`. | The user's choice. [ADR 0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md) records it with the dev and test design. |
| D14 | **An unreachable database stops startup with one message.** `DatabaseInitializer` translates a connection failure or a rejected login into one `InvalidOperationException` naming host, port, database and user (never the password) and the command `docker compose up -d --wait`. No retry loop, no retrying execution strategy. | Nothing in the app works without the database; a clear, immediate failure beats a half-started API. On localhost a stopped server refuses the connection at once. |
| D15 | **Tests use the local server, one empty database per test class** (`reqmapper_test_<random>`), created and dropped by `tests/ReqMapper.Testing.Database`; server from `REQMAPPER_TEST_POSTGRES` or the dev compose default. A stopped server fails every database test at once with "Database tests failed: PostgreSQL is not reachable at ... Start PostgreSQL: docker compose up -d --wait". Only database test classes need it. No Testcontainers (user decision). | Parallel classes and the two parallel test assemblies cannot share rows; separate databases need no reset logic and test the real migrations. The Stop hook stays unchanged and unskipped. |
| D16 | **Weekly hours take at most two decimals (user decision, 2026-11-27).** `WeeklyCapacity.Create` adds `ResourcePool.WeeklyCapacityTooPrecise` when `decimal.Round(hours, ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces) != hours`, next to the range rule, so both come back together. 37.5 and 37.25 are valid; 37.125 is rejected. The check compares values, not `decimal.Scale`, so `37.500` (scale 3, value 37.5) is valid. The column becomes `numeric(5,2)`; `TeamMemberRulesResponse` adds `MaximumWeeklyCapacityDecimalPlaces`, from which the UI derives its number field `step` (0.01) and hint. The planning policy values obey the same limit. | The user's choice: two decimals cover what a planner writes (37.5, 37.25), and a fixed scale lets the column match the Domain exactly. The limit has one home (`ResourcePoolLimits`); the UI reads it from the API for the same reason as D10. |

## 2. Design

### ReqMapper.Domain (pure C#)
`Results/`
- `ResultError(string Code, string Message, ErrorType Type, string? Target = null)` (sealed
  record): one failure; `Target` is the domain property path (`WeeklyCapacityHours`,
  `Skills[1].Proficiency`).
- `ErrorType`: `Validation | NotFound | Conflict | Failure`.
- `Result`, `Result<T>`: success or a non-empty `IReadOnlyList<ResultError>`. The factories
  `Result.Success<T>(T)` and `Result.Failure<T>(...)` are on the non-generic `Result`;
  `Result<T>` has no public factories (CA1000).

`Ownership/`
- `UserId` (`readonly record struct` over `Guid`, rejects `Guid.Empty`): the owner of a record.

`ResourcePool/`
- `MemberId` (`readonly record struct` over `Guid`, `New()` uses `Guid.CreateVersion7()`): the
  team member identity; the name matches the agents plan.
- `WeeklyCapacityPolicy(decimal DefaultHours, decimal MaximumHours)`: the two planning-policy
  values FR-1 needs; its constructor enforces `0 < Default <= Maximum` and that both have at most
  `MaxWeeklyCapacityDecimalPlaces` decimals (a policy whose default the Domain would reject
  is a programming error; `PlanningPolicyOptionsValidator` reports it first with the setting name).
- `WeeklyCapacity` (value object, `decimal Hours`): `Create(decimal, WeeklyCapacityPolicy)`
  → `Result<WeeklyCapacity>`; rules `0 < hours <= policy.MaximumHours` and at most
  `ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces` decimals (D16). Both rules always run, and
  every failure is returned (range first, then precision), so `TeamMemberProfile.Create` reports
  them with the other errors.
- `Proficiency` (value object, `int Value`, `Minimum = 1`, `Maximum = 5`): `Create(int)` →
  `Result<Proficiency>`.
- `SkillName` (value object, `DisplayName`, `Key`): `Create(string)` → `Result<SkillName>`; the
  only place the normalisation rule (D4) is written.
- `MemberSkill(SkillName Name, Proficiency Proficiency)`: one skill of a member.
- `SkillEntry(string Name, int Proficiency)`: raw input for one skill, before the rules run.
- `TeamMemberProfile` (value object: `Name`, `WeeklyCapacity`, `IReadOnlyList<MemberSkill>`):
  `Create(string name, decimal weeklyCapacityHours, IReadOnlyList<SkillEntry> skills,
  WeeklyCapacityPolicy policy)` → `Result<TeamMemberProfile>` with **all** errors (D2).
- `TeamMember` (aggregate root): `MemberId Id`, `UserId OwnerId` (set once in `Create`), `Name`,
  `WeeklyCapacity`, `Skills` (in entry order); `Create(UserId owner, TeamMemberProfile)` and
  `Update(TeamMemberProfile)`. Neither can fail: the profile is already valid.
- `ResourcePoolErrors`: the named errors (codes and messages, see §3.3).
- `ResourcePoolLimits`: `MaxNameLength = 100`, `MaxSkillNameLength = 60`, `MaxSkillsPerMember = 30`,
  `MaxWeeklyCapacityDecimalPlaces = 2` (D16).

### ReqMapper.Application
`Ownership/ICurrentUser` (port, ADR 0012): `UserId Id { get; }`.

`ResourcePool/` (one folder per use case, one public `HandleAsync`, ADR 0005)
- `ITeamMemberRepository` (port): `ListAsync`, `FindAsync`, `Add`, `Remove`, `SaveChangesAsync`.
- `ListTeamMembers/ListTeamMembersHandler`: all members of the current owner, ordered by name
  (case-insensitive), then ID.
- `GetTeamMember/GetTeamMemberHandler`: one member or `NotFound`.
- `AddTeamMember/AddTeamMemberHandler`: applies the default capacity when the request has none,
  builds the profile, creates the member with `currentUser.Id` as owner.
- `UpdateTeamMember/UpdateTeamMemberHandler`: replaces name, capacity and skills.
- `DeleteTeamMember/DeleteTeamMemberHandler`: removes, or `NotFound`.
- `GetTeamMemberRules/GetTeamMemberRulesHandler`: default and maximum weekly hours (from
  `WeeklyCapacityPolicy`), the hours decimals limit (from
  `ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces`) and the proficiency scale (from
  `Proficiency.Minimum` / `Maximum`), so the form can pre-fill 40 h, state the limits, set the
  hours hint and offer the proficiency options (D10, D16).
- `TeamMemberResponse`, `MemberSkillResponse`, `TeamMemberRulesResponse`, commands and queries;
  `ResourcePoolMappings.ToResponse()`.

`Integrations/`
- `ILlmEndpointStatusReader` (port): reads the cached probe results; implemented in
  Infrastructure.
- `GetLlmEndpointStatus/GetLlmEndpointStatusHandler`: maps the cached results to
  `LlmEndpointStatusResponse`, including the human reason text for each failure kind.

`DependencyInjection.AddApplication()`: registers the handlers (scoped), explicitly.

### ReqMapper.Infrastructure
`Ownership/`
- `OwnershipOptions` (`Ownership:BuiltInUserId`, a non-empty GUID) and its validator.
- `SingleUserCurrentUser` (`ICurrentUser`): returns the configured built-in user (ADR 0012).

`Planning/`
- `PlanningPolicyOptions` (`PlanningPolicy:DefaultWeeklyCapacityHours` = 40,
  `MaximumWeeklyCapacityHours` = 60) and `PlanningPolicyOptionsValidator` (adds: each value has
  at most `ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces` decimals, D16); registers the domain
  `WeeklyCapacityPolicy` as a singleton built from the validated options. Day 5 adds the other
  policy values here; no placeholders now.

`Persistence/` (PostgreSQL through `Npgsql.EntityFrameworkCore.PostgreSQL`, D13)
- `PersistenceOptions` (`Persistence:ConnectionString`, an Npgsql connection string;
  `Persistence:SeedSampleTeam`) + `PersistenceOptionsValidator`: fails when the connection
  string is missing ("Persistence:ConnectionString is required. Set it with dotnet user-secrets
  or the Persistence__ConnectionString environment variable; Development uses
  appsettings.Development.json and compose.yaml."), when `NpgsqlConnectionStringBuilder`
  cannot parse it, or when `Host` or `Database` is empty. The message never echoes the value.
- `ReqMapperDbContext`: `DbSet<TeamMember>`; `CurrentOwnerId` instance property reading
  `ICurrentUser`; the owner filter applied in its own `OnModelCreating` as a **named** query
  filter (`"Owner"`, EF Core 10) referencing that property, never a captured value (ADR 0012).
  Registered with `UseNpgsql(connectionString)`, no `EnableRetryOnFailure` (D14).
- `Configurations/TeamMemberConfiguration`: table `TeamMembers`; skills as `OwnsMany` table
  `TeamMemberSkills`. Column types on PostgreSQL:
  - `Id` (`MemberId`) and `OwnerId` (`UserId`): `HasConversion` to `Guid` → `uuid`.
    `MemberId` values are `Guid.CreateVersion7()`, created in the Domain (`ValueGeneratedNever`);
    their time order keeps B-tree inserts at the end of the primary-key index.
  - `OwnerId` index, used by the owner filter, which EF translates to a parameter
    (`WHERE "OwnerId" = @p`), so one cached plan serves every owner.
  - `Name`: `varchar(100)` (`HasMaxLength`).
  - `WeeklyCapacityHours`: **`numeric(5,2)`** (D16), set with
    `HasPrecision(WeeklyCapacityHoursPrecision, ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces)`,
    where `WeeklyCapacityHoursPrecision = 5` is a named constant in `TeamMemberConfiguration`.
    The scale is the Domain's decimals limit, so every value the Domain accepts is stored exactly
    and nothing is rounded. Precision 5 leaves three integer digits (up to 999.99), which holds the
    highest maximum a policy can configure (`MaximumWeeklyCapacityHours` <= 168, the hours in a
    week; §3.5); precision 4 (99.99) would reject a valid 100–168 h policy. The
    validator's 168 ceiling, not the column, is the rule; the column only has to fit it.
    PostgreSQL returns the value at scale 2 (37.5 is read back as `37.50m`, equal to `37.5m`), so
    the response serialises as `37.50`; JSON consumers compare numbers, not text.
  - Skills: `DisplayName` and `Key` `varchar(60)`, `Proficiency` `integer`, an explicit
    **`Position`** `integer` for entry order (PostgreSQL returns rows in no guaranteed order,
    and the identity key alone does not record order after an update), shadow key
    (`TeamMemberId`, `Id` identity).
  - **Unique index (`TeamMemberId`, `Key`)** as the database backstop for AC 6. It is
    case-insensitive *by construction*: `Key` is already the normalised upper-case NFC form
    (D4, ADR 0013), so no `citext`, ICU collation or `lower()` index is used; the
    normalisation keeps one home, in C#. A violation surfaces as `DbUpdateException` with a
    `PostgresException` of SQLSTATE `23505`.
  - Skills have no `OwnerId`: they are reached only through the aggregate (ADR 0012 rule).
  - Table and column names are EF's quoted PascalCase (`"TeamMembers"`); no naming-convention
    package.
- `Repositories/TeamMemberRepository` (`ITeamMemberRepository`). Name ordering stays in C#
  (`ListTeamMembersHandler`), so PostgreSQL's collation never decides it.
- `Migrations/` (generated for PostgreSQL): `InitialResourcePool`.
- `DatabaseInitializer` (`IHostedService`, awaited in `StartAsync`): reads
  `GetAppliedMigrationsAsync()`, runs `MigrateAsync`, then, when no migration had been applied
  before (D5), calls the seeder in a new scope. A connection failure (`NpgsqlException` that is
  not a `PostgresException`) or a rejected login (`PostgresException` with SQLSTATE `28P01` or
  `28000`) is translated by `DatabaseConnectionFailure` into the D14 exception; anything else
  propagates unchanged.
- `DatabaseConnectionFailure` (static, small): builds that message from the exception and an
  `NpgsqlConnectionStringBuilder` (host, port, database, user; never the password). Its own
  type so the text is unit-tested without a server.
- `Seeding/SampleTeamSeeder` and `Seeding/SampleTeam` (the 9 profiles below, built through
  `TeamMemberProfile.Create`, so they obey the same rules).
- Removed: `DatabaseLocation` (it resolved a SQLite file path against the content root; a
  server connection string has no file).

`Ai/` (ai-agent-engineer, `configure-llm-provider` skill, minus §3 per D8)
- `Options/LlmOptions`, `LlmEndpointOptions`, `LlmRouteOptions`, `LlmFallbackOptions`,
  `LlmResilienceOptions`, `LlmStartupProbeOptions`, `StructuredOutputSupport`; `Default` is
  nullable under the all-or-nothing rule (D1).
- `Options/LlmOptionsValidator`: every rule of the skill §1 plus D1; each message names the
  setting path.
- `LlmEndpointRegistry`: endpoint name + model → `IChatClient` (OpenAI SDK with base URL,
  `ApiKeyCredential`, `ClientRetryPolicy(MaxRetriesPerEndpoint)`, `NetworkTimeout`, and an
  `HttpClientPipelineTransport` over the named `HttpClient` `"Llm"` from `IHttpClientFactory`,
  with `Timeout = InfiniteTimeSpan` so `AttemptTimeout` governs).
- `Middleware/FallbackChatClient` (Chain of Responsibility, ADR 0010): ordered chain, transient
  classification, blank-content retry, tool-calling skip, no fallback after the first streamed
  update.
- `LlmServiceCollectionExtensions.AddReqMapperLlm()`: options, registry, unkeyed default client
  and one keyed client per `Llm:Agents` entry (`ChatClientBuilder` + `UseOpenTelemetry()` +
  `UseLogging()` around each `FallbackChatClient`), probe, cache and health check. When not
  configured: only options, probe cache (state `NotConfigured`) and health check.
- `LlmEndpointProbe` (`BackgroundService`): probes each endpoint once, in parallel, inside the
  overall timeout; logs each outcome; never throws out of `ExecuteAsync`.
- `LlmEndpointProbeResults` (singleton cache, implements `ILlmEndpointStatusReader`): per
  endpoint name, the outcome, failure kind, HTTP status, checked-at time (`TimeProvider`) and
  duration; a completion signal.
- `LlmEndpointHealthCheck` (`IHealthCheck`, reads the cache only): `Healthy` when not configured
  or every endpoint is reachable; `Degraded` while the probe runs or when some endpoint fails but
  the default chain has a reachable entry; `Unhealthy` when no entry of the default chain is
  reachable (ADR 0010).
- `LlmLog`: source-generated `[LoggerMessage]` methods (no key, prompt or body ever).

`DependencyInjection.AddInfrastructure()`: persistence, ownership, planning policy,
`TimeProvider.System`, explicitly. `AddReqMapperLlm()` is called from the Api composition root,
as the skill says.

### ReqMapper.Agents.Abstractions (ai-agent-engineer)
Pulled forward from the agents plan step 2, because the `Llm:Agents` validation needs it:
- `AgentNames`: the eight constants (`RequirementsAnalyst`, `SolutionArchitect`,
  `TaskDecomposer`, `ResourceMatcher`, `GapRiskReviewer`, `SkillAliasSuggester`,
  `WhatIfParser`, `Presentation`).
- `AgentDescriptor(string Name, bool RequiresToolCalling, bool AcceptsExternalTools)`.
- `AgentCatalog.All`: one descriptor per name; tool calling for SolutionArchitect,
  TaskDecomposer, ResourceMatcher; external tools for SolutionArchitect, GapRiskReviewer.

No package reference is added to Abstractions on Day 1. No port (`IResourcePoolSource`,
`ISkillNameNormaliser`) is added before the day that uses it.

### ReqMapper.Agents, ReqMapper.Agents.Presentation
No change.

### ReqMapper.Api
- `Endpoints/ResourcePool/ResourcePoolEndpoints.MapResourcePoolEndpoints()` (routes in §3.4).
- `Endpoints/Integrations/IntegrationsEndpoints.MapIntegrationsEndpoints()`.
- `Http/ResultHttpMapping` (`ToProblem()`): `ErrorType` → status; validation errors →
  `HttpValidationProblemDetails` with keys from `ResultError.Target`, camel-cased in every path
  segment (D11); several errors on one key are kept in order.
- `AddApi()`: adds `JsonStringEnumConverter` to the HTTP JSON options.
- `Program`: adds `.AddReqMapperLlm()`; `UserSecretsId` in the csproj (`dotnet user-secrets init`).
- `appsettings.json` / `appsettings.Development.json`: §3.5.

### src/web (Angular)
- `core/layout/`: app shell with navigation (Resource Pool is the only entry on Day 1).
- `core/http/problem-details.ts`: narrows an `HttpErrorResponse` body to `ValidationProblem` or
  `ProblemDetails` (no `any`).
- `shared/ui/`: the first design-system components the UX spec defines (button, text and
  number field with error text, confirm dialog, empty, loading and error states); tokens in
  `src/styles.scss`.
- `features/resource-pool/`: `resource-pool.routes.ts`; `data-access/resource-pool-api.service.ts`,
  `resource-pool.store.ts`, `models/*.model.ts`; `pages/resource-pool-page`; `components/`
  `team-member-list`, `team-member-form`, `skill-rows-editor`. Default route redirects to
  `/resource-pool`.
- No screen for the endpoint status (user decision).

### Patterns used
- **Ports and adapters** (`ICurrentUser`, `ITeamMemberRepository`, `ILlmEndpointStatusReader`):
  Application declares what it needs; Infrastructure provides it.
- **Value objects with factory methods returning `Result`** (`WeeklyCapacity`, `Proficiency`,
  `SkillName`, `TeamMemberProfile`): each rule written once.
- **Chain of Responsibility** (`FallbackChatClient`, ADR 0010).
- **Cache-aside for the probe**: probed once, read many times, so health polling costs nothing.

### Sample team (seeded, D5)
Chosen for later demos: "Rahul" for What-If (Day 7); `C#`, `ASP.NET Core` and `.NET` held by
different people for the alias demo (Day 2); no `Go`, for the mandated-gap demo; specialists and
multi-skilled people for the allocator (Day 5); three capacities other than 40 h.

| Name | h/week | Skills (proficiency) |
|---|---|---|
| Rahul Mehta | 40 | C# 5, ASP.NET Core 5, SQL Server 4, Angular 3, Azure 3 |
| Sofia Rossi | 40 | Angular 5, TypeScript 5, RxJS 4, CSS 4 |
| Daniel Okafor | 40 | Java 5, Spring Boot 4, PostgreSQL 4, Kafka 3 |
| Mei Lin | 32 | Python 5, PostgreSQL 3, Docker 3, Machine Learning 4 |
| Lukas Weber | 40 | Kubernetes 5, Docker 5, Terraform 4, Azure 4, GitHub Actions 4 |
| Aisha Khan | 40 | React 4, TypeScript 4, Node.js 4, MongoDB 3, Angular 2 |
| Tomás García | 24 | Test Automation 5, Playwright 4, Selenium 4, C# 3 |
| Priya Nair | 40 | .NET 4, C# 4, Azure 3, SQL Server 3, Power BI 3 |
| Emma Johansson | 36 | Business Analysis 5, Scrum 4, SQL 3, Power BI 2 |

## 3. Contracts

### 3.1 Ports and public library API

```csharp
// ReqMapper.Application/Ownership
public interface ICurrentUser { UserId Id { get; } }

// ReqMapper.Application/ResourcePool
public interface ITeamMemberRepository
{
    Task<IReadOnlyList<TeamMember>> ListAsync(CancellationToken cancellationToken);   // AsNoTracking
    Task<TeamMember?> FindAsync(MemberId id, CancellationToken cancellationToken);     // tracked; null = not found (or another owner's)
    void Add(TeamMember member);
    void Remove(TeamMember member);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

// ReqMapper.Application/Integrations
public interface ILlmEndpointStatusReader { LlmProbeSnapshot Read(); }
public sealed record LlmProbeSnapshot(LlmProbeState State, IReadOnlyList<LlmEndpointProbeResult> Endpoints);
public enum LlmProbeState { NotConfigured, Running, Completed }
public sealed record LlmEndpointProbeResult(string EndpointName, string Model, LlmEndpointReachability Reachability,
    LlmProbeFailureKind? FailureKind, int? HttpStatusCode, DateTimeOffset? CheckedAt, TimeSpan? Duration);
public enum LlmEndpointReachability { Pending, Reachable, Unreachable }
public enum LlmProbeFailureKind { Timeout, ConnectionFailed, Unauthorized, HttpError, Unexpected }

// ReqMapper.Agents.Abstractions (public, XML-documented)
public static class AgentNames { public const string RequirementsAnalyst = "RequirementsAnalyst"; /* ... eight in total */ }
public sealed record AgentDescriptor(string Name, bool RequiresToolCalling, bool AcceptsExternalTools);
public static class AgentCatalog { public static IReadOnlyList<AgentDescriptor> All { get; } }
```

`LlmProbeSnapshot` and its parts are Application records (no `Microsoft.Extensions.AI` type),
so the port stays in Application's vocabulary.

### 3.2 DTOs (Application, serialised camelCase, enums as strings)

| Record | Fields |
|---|---|
| `AddTeamMemberRequest` | `string Name`, `decimal? WeeklyCapacityHours` (absent → policy default), `IReadOnlyList<SkillRequest> Skills` |
| `UpdateTeamMemberRequest` | `string Name`, `decimal WeeklyCapacityHours` (required), `IReadOnlyList<SkillRequest> Skills` |
| `SkillRequest` | `string Name`, `int Proficiency` |
| `TeamMemberResponse` | `Guid Id`, `string Name`, `decimal WeeklyCapacityHours`, `IReadOnlyList<MemberSkillResponse> Skills` (entry order) |
| `MemberSkillResponse` | `string Name` (display name), `int Proficiency` |
| `TeamMemberRulesResponse` | `decimal DefaultWeeklyCapacityHours`, `decimal MaximumWeeklyCapacityHours`, `int MaximumWeeklyCapacityDecimalPlaces` (D16, today 2), `int MinimumProficiency`, `int MaximumProficiency` (D10) |
| `LlmEndpointStatusResponse` | `LlmProbeState Probe`, `IReadOnlyList<LlmEndpointStatusItem> Endpoints` (ordered by name) |
| `LlmEndpointStatusItem` | `string Name`, `string Model`, `LlmEndpointReachability Status`, `LlmProbeFailureKind? FailureKind`, `int? HttpStatusCode`, `string? Reason`, `DateTimeOffset? CheckedAt`, `int? DurationMilliseconds` |

Request records are bound by the endpoint and passed to the handler as its command (one record
fewer per use case; the Api does not reshape them). A null `Skills` list is treated as empty, so
it yields the "at least one skill" error, not a 500.

`Reason` examples (built by the handler from the failure kind, never from a response body):
"Reachable." · "Timed out after 15 s." · "Could not connect (DNS or network)." · "The endpoint
rejected the API key (HTTP 401). Check Llm:Endpoints:Gemini:ApiKey." · "The endpoint answered
HTTP 404; check BaseUrl and Model." · "Unexpected error; see the log." No key, URL query string,
prompt or response body appears in any DTO or log line.

*Settled in the build (2026-11-27,
[`GetLlmEndpointStatusHandler`](../../src/App/ReqMapper.Application/Integrations/GetLlmEndpointStatus/GetLlmEndpointStatusHandler.cs)):*

| Status / failure kind | `Reason` |
|---|---|
| `Pending` | `null` (not checked yet) |
| `Reachable` | "Reachable." |
| `Timeout` | "Timed out after {n} s.", `n` = the measured duration rounded to whole seconds (the probe stops at the configured timeout, so this is that timeout); "Timed out." when no duration was recorded |
| `ConnectionFailed` | "Could not connect (DNS or network)." |
| `Unauthorized` | "The endpoint rejected the API key (HTTP {status}). Check Llm:Endpoints:{name}:ApiKey." |
| `HttpError` | "The endpoint answered HTTP {status}; check BaseUrl and Model." |
| any other kind | "Unexpected error; see the log." |

`{status}` is "unknown" when no HTTP status was recorded; numbers use the invariant culture. The
endpoints are ordered by name, case-insensitive, and `DurationMilliseconds` is the duration in
whole milliseconds.

### 3.3 Domain errors (`ResourcePoolErrors`), all `ErrorType.Validation`

| Code | Target | Message |
|---|---|---|
| `ResourcePool.NameRequired` | `Name` | "Enter a name." |
| `ResourcePool.NameTooLong` | `Name` | "The name can have at most 100 characters." |
| `ResourcePool.WeeklyCapacityOutOfRange` | `WeeklyCapacityHours` | "Weekly capacity must be more than 0 and at most {max} hours." |
| `ResourcePool.WeeklyCapacityTooPrecise` | `WeeklyCapacityHours` | "Weekly capacity can have at most {decimals} decimal places." (from `ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces`; today "at most 2 decimal places"). Returned with `WeeklyCapacityOutOfRange` when both fail (D16). |
| `ResourcePool.SkillsRequired` | `Skills` | "Add at least one skill." |
| `ResourcePool.TooManySkills` | `Skills` | "A member can have at most 30 skills." |
| `ResourcePool.SkillNameRequired` | `Skills[i].Name` | "Enter a skill name." |
| `ResourcePool.SkillNameTooLong` | `Skills[i].Name` | "A skill name can have at most 60 characters." |
| `ResourcePool.ProficiencyOutOfRange` | `Skills[i].Proficiency` | "Proficiency must be from {min} to {max}." (from `Proficiency.Minimum` / `Maximum`; today "from 1 to 5") |
| `ResourcePool.DuplicateSkill` | `Skills[i].Name` (the later one) | "'{display}' is the same skill as '{first display}'." |
| `ResourcePool.TeamMemberNotFound` (`NotFound`) | none | "No team member with ID {id} was found." |

### 3.4 Endpoints

All under `/api`. Failures are RFC 7807 (`application/problem+json`).

| Method and route | Success | Failures |
|---|---|---|
| `GET /api/resource-pool/members` | `200` `TeamMemberResponse[]` | none |
| `GET /api/resource-pool/members/{memberId:guid}` | `200` `TeamMemberResponse` | `404` ProblemDetails |
| `POST /api/resource-pool/members` | `201` `TeamMemberResponse`, `Location: /api/resource-pool/members/{id}` | `400` ValidationProblem; `400` malformed JSON (framework) |
| `PUT /api/resource-pool/members/{memberId:guid}` | `200` `TeamMemberResponse` | `400` ValidationProblem; `404` |
| `DELETE /api/resource-pool/members/{memberId:guid}` | `204` | `404` |
| `GET /api/resource-pool/member-rules` | `200` `TeamMemberRulesResponse` | none |
| `GET /api/integrations/llm-endpoints` | `200` `LlmEndpointStatusResponse` (also when not configured: `probe: "NotConfigured"`, `endpoints: []`) | none |
| `GET /health` (existing) | `200` `Healthy` / `Degraded`; `503` `Unhealthy` (from the cache, §2) | none |

`404` for another owner's member, never `403`: the owner filter makes it invisible (AC 11).
Validation is `400`, the ASP.NET Core default for `ValidationProblem`, so a malformed body and a
broken rule have the same status. Every `errors` key is camelCase in every segment (D11):
`name`, `weeklyCapacityHours`, `skills`, `skills[i].name`, `skills[i].proficiency`. Only
`ToProblem()` produces these keys; the framework's malformed-JSON `400` does not follow them.
Example body:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "weeklyCapacityHours": [ "Weekly capacity must be more than 0 and at most 60 hours." ],
    "skills[1].name": [ "'c#' is the same skill as 'C#'." ]
  }
}
```

The route `/api/integrations/llm-endpoints` sits next to the planned
`/api/integrations/external-tools` (agents plan §3.3).

### 3.5 Configuration

`appsettings.json` (checked in):

```json
"Ownership": { "BuiltInUserId": "8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01" },
"Persistence": { "SeedSampleTeam": false },
"PlanningPolicy": { "DefaultWeeklyCapacityHours": 40, "MaximumWeeklyCapacityHours": 60 },
"Llm": {
  "Resilience": { "MaxRetriesPerEndpoint": 2, "AttemptTimeout": "00:02:00" },
  "StartupProbe": { "Timeout": "00:00:15" }
}
```

`appsettings.json` has **no connection string**: outside Development, `Persistence:ConnectionString`
comes from user secrets or the `Persistence__ConnectionString` environment variable, and startup
fails with the validator's message when it is missing.

`appsettings.Development.json` adds the dev server (D13):

```json
"Persistence": {
  "ConnectionString": "Host=127.0.0.1;Port=5432;Database=reqmapper;Username=reqmapper;Password=reqmapper-dev-only",
  "SeedSampleTeam": true
}
```

`127.0.0.1`, not `localhost`, so the driver does not try `::1` first while the container
listens on IPv4 loopback only. The password is a **dev-only value, not a secret** (ADR 0019):
the server accepts loopback connections only and holds throwaway demo data. A developer who
changes it in `compose.yaml` (through `REQMAPPER_POSTGRES_PASSWORD`) or moves the port overrides
the connection string with `dotnet user-secrets set "Persistence:ConnectionString" "..."`.

`compose.yaml` (repository root, checked in):

```yaml
name: reqmapper
services:
  postgres:
    image: postgres:18
    environment:
      POSTGRES_USER: reqmapper
      POSTGRES_PASSWORD: ${REQMAPPER_POSTGRES_PASSWORD:-reqmapper-dev-only}
      POSTGRES_DB: reqmapper
    ports:
      - "127.0.0.1:${REQMAPPER_POSTGRES_PORT:-5432}:5432"
    volumes:
      - reqmapper-postgres-data:/var/lib/postgresql
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U reqmapper -d reqmapper"]
      interval: 2s
      timeout: 3s
      retries: 15
      start_period: 5s
volumes:
  reqmapper-postgres-data:
```

- Binding to `127.0.0.1` keeps the server off the network (NFR-6). From image 18 the volume is
  mounted at `/var/lib/postgresql`, not `/var/lib/postgresql/data` ([evaluation](../dependencies/day1-foundation-packages.md#npgsqlentityframeworkcorepostgresql-and-npgsql)).
- `POSTGRES_USER` is a superuser inside the container, so the API's `MigrateAsync` and the
  tests' `CREATE DATABASE` / `DROP DATABASE` work without extra grants.
- Reset everything: `docker compose down -v` (deletes the volume, so the next start seeds again).

README "Run it" adds Docker Desktop to the prerequisites and, before `dotnet test` and
`dotnet run`:

```
docker compose up -d --wait      # PostgreSQL on 127.0.0.1:5432; returns when healthy
```

`docs/setup/llm-user-secrets.example.json` (checked in, **no keys**; model names are examples
until the provider spike, ADR 0010):

```json
{
  "Llm": {
    "Endpoints": {
      "DeepSeek": { "BaseUrl": "https://api.deepseek.com", "Model": "deepseek-chat", "StructuredOutput": "JsonObject", "ToolCalling": true },
      "Gemini":   { "BaseUrl": "https://generativelanguage.googleapis.com/v1beta/openai/", "Model": "gemini-flash-latest", "StructuredOutput": "JsonSchema", "ToolCalling": true }
    },
    "Default": { "Endpoint": "Gemini", "Fallbacks": [ { "Endpoint": "DeepSeek" } ] },
    "Agents": {
      "RequirementsAnalyst": { "Endpoint": "DeepSeek", "Fallbacks": [ { "Endpoint": "Gemini" } ] }
    }
  }
}
```

README "Run it" (PowerShell):

```
Get-Content docs/setup/llm-user-secrets.example.json -Raw | dotnet user-secrets set --project src/App/ReqMapper.Api
dotnet user-secrets set "Llm:Endpoints:DeepSeek:ApiKey" "<key>" --project src/App/ReqMapper.Api
dotnet user-secrets set "Llm:Endpoints:Gemini:ApiKey" "<key>" --project src/App/ReqMapper.Api
```

The README also shows the one-endpoint variant (only Gemini, `Default` without fallbacks, no
`Agents`).

**What each developer sees** (D1):

| Situation | Startup | `GET /api/integrations/llm-endpoints` | Log |
|---|---|---|---|
| No `Llm` endpoints anywhere (fresh clone, today) | starts | `probe: NotConfigured`, `endpoints: []` | one warning: "LLM endpoints are not configured; set Llm:Endpoints and Llm:Default (see README)" |
| Example applied, a key missing | **fails** | n/a | `Llm:Endpoints:DeepSeek:ApiKey is required. Set it with dotnet user-secrets ...` (AC 9) |
| Both keys set, one provider down | starts | that endpoint `Unreachable` with reason; the other `Reachable` | one warning per failing endpoint (AC 10) |
| PostgreSQL not started (D14) | **fails** before serving | n/a | `PostgreSQL is not reachable at 127.0.0.1:5432 (database 'reqmapper', user 'reqmapper'). Start it with 'docker compose up -d --wait' from the repository root, then start the API again.` |
| Wrong database password (D14) | **fails** | n/a | `PostgreSQL at 127.0.0.1:5432 rejected the login for user 'reqmapper'. Check Persistence:ConnectionString (user secrets) against compose.yaml.` |
| Not Development, no connection string | **fails** | n/a | `Persistence:ConnectionString is required. Set it with dotnet user-secrets or the Persistence__ConnectionString environment variable; ...` |

**Validation messages** (each names the setting, AC 9), for example:
`Llm:Endpoints:Gemini:BaseUrl must be an absolute http or https URL.` ·
`Llm:Agents:SolutionArchitect:Endpoint names 'Gemni', which is not in Llm:Endpoints (known: DeepSeek, Gemini).` ·
`Llm:Agents:Archtect is not a known agent (known: RequirementsAnalyst, ...).` ·
`Llm:Default is required when Llm:Endpoints has entries.` ·
`PlanningPolicy:DefaultWeeklyCapacityHours (70) must not exceed PlanningPolicy:MaximumWeeklyCapacityHours (60).`
Ranges: `MaxRetriesPerEndpoint` 0–5, `AttemptTimeout` > 0 and <= 10 min (ADR 0010),
`StartupProbe:Timeout` > 0 and <= 2 min, `MaximumWeeklyCapacityHours` <= 168.

### 3.6 Angular models (`features/resource-pool/data-access/models/`)

```ts
export interface TeamMember { id: string; name: string; weeklyCapacityHours: number; skills: MemberSkill[]; }
export interface MemberSkill { name: string; proficiency: number; }
export interface AddTeamMemberRequest { name: string; weeklyCapacityHours?: number; skills: MemberSkill[]; }
export interface UpdateTeamMemberRequest { name: string; weeklyCapacityHours: number; skills: MemberSkill[]; }
export interface TeamMemberRules {
  defaultWeeklyCapacityHours: number; maximumWeeklyCapacityHours: number;
  maximumWeeklyCapacityDecimalPlaces: number;
  minimumProficiency: number; maximumProficiency: number;
}
// core/http
export interface ProblemDetails { type?: string; title: string; status: number; detail?: string; }
export interface ValidationProblem extends ProblemDetails { errors: Record<string, string[]>; }
```

Fields the screens need: list (name, weekly hours, skills with proficiency); form (name, weekly
hours pre-filled from `defaultWeeklyCapacityHours` with the maximum and the decimals limit shown
as a hint built from `maximumWeeklyCapacityHours` and `maximumWeeklyCapacityDecimalPlaces`
("Up to {max} hours, with at most {decimals} decimal places, for example 37.5."; singular for 1,
"whole hours only" for 0; the UI holds no 60 and no 2, D16). The field is the design system's
number field, `type="text" inputmode="decimal"`: no spinner, so it renders no `step`, `min` or
`max` attributes. Hours display in shortest form through one shared formatter in
`features/resource-pool/` (the API's `40.00` shows "40 h per week" and pre-fills 40, `37.50`
shows "37.5"; no `toFixed`, no locale formatting, no rounding). Skill rows of
name + proficiency, whose options run from `minimumProficiency` to `maximumProficiency` and whose
hint text uses the same two values (D10); add and remove row); errors per field from `errors` keys
(`name`, `weeklyCapacityHours`, `skills`, `skills[i].name`, `skills[i].proficiency`, D11);
delete confirmation with the member's name. Gaps G1–G3 from the UX spec are resolved in D10–D12.
The UI does not check the decimals or the range itself (Angular forms are `novalidate`), and a value such as 37.125 is sent, rejected by the Domain, and shown
under the hours field from `errors.weeklyCapacityHours`, like the range error (one copy of the rule).

**Store behaviour (D12)**: `load()` keeps the API order. `add` appends the created member at
the end; `update` replaces the member at its current index; `delete` removes it. None of them
sorts; the next `load()` shows the server order.

## 4. Flow

### 4.1 Startup

1. `Program` builds the host. `ValidateOnStart` runs every options validator (`Ownership`,
   `Persistence`, `PlanningPolicy`, `Llm`); any failure stops startup with the setting named (AC 9).
2. `DatabaseInitializer.StartAsync`: `GetAppliedMigrationsAsync` is empty → this start applies
   the first migration (the `reqmapper` database may already exist, empty, from compose) →
   `MigrateAsync` → in a new scope, `SampleTeamSeeder` adds the 9 members for the built-in owner
   if `SeedSampleTeam` and the owner has none (AC 1). Migrations already recorded → migrate
   only, never seed. Server unreachable or login rejected → the D14 exception; the host logs it
   ("Hosting failed to start") and exits with a non-zero code before Kestrel serves anything.
3. `LlmEndpointProbe` starts in the background (in .NET 10 the whole `ExecuteAsync` runs off the
   startup path). Not configured → state `NotConfigured`, one warning, done. Otherwise state
   `Running`; for each endpoint, in parallel: one `GetResponseAsync` with one short user message
   and `MaxOutputTokens` = a small named constant, via the registry's endpoint client, all under
   `StartupProbe:Timeout`. Any HTTP success is `Reachable` (content is not judged).
4. Kestrel already serves requests while step 3 runs (AC 10).

### 4.2 Add a member (main scenario)

```mermaid
sequenceDiagram
    actor User
    participant Web as Angular (store)
    participant Api as ResourcePoolEndpoints
    participant H as AddTeamMemberHandler
    participant D as TeamMemberProfile / TeamMember
    participant R as TeamMemberRepository (EF, owner filter)
    User->>Web: Open form (capacity pre-filled 40, proficiency options from member-rules)
    User->>Web: Name, skills, Save
    Web->>Api: POST /api/resource-pool/members
    Api->>H: HandleAsync(request)
    H->>D: TeamMemberProfile.Create(name, hours ?? policy.Default, skills, policy)
    D-->>H: Result<TeamMemberProfile> (ok)
    H->>D: TeamMember.Create(currentUser.Id, profile)
    H->>R: Add, SaveChangesAsync
    H-->>Api: Result<TeamMemberResponse>
    Api-->>Web: 201 + Location + body
    Web-->>User: New member appended at the end of the list (AC 2, D12)
```

### 4.3 Failure: duplicate skill (AC 6)

1. `POST` with skills `C#` (4) and ` c# ` (3).
2. `TeamMemberProfile.Create`: both keys are `C#`; adds `DuplicateSkill` with target
   `Skills[1].Name`. Other rules are checked too, so every error comes back at once.
3. The handler returns the failure without touching the repository; nothing is saved.
4. `ToProblem()` → `400` ValidationProblem, key `skills[1].name`.
5. The form shows the message under the second skill row.

### 4.4 Failure: one endpoint down (AC 10)

1. DeepSeek times out; Gemini answers.
2. The probe records DeepSeek `Unreachable` / `Timeout`, logs a warning (endpoint name and kind
   only), Gemini `Reachable`; state `Completed`.
3. `GET /api/integrations/llm-endpoints` → both items, DeepSeek with "Timed out after 15 s.";
   `/health` → `Degraded` (the default chain still has Gemini).

### 4.5 Failure: PostgreSQL is down when the Stop hook runs the tests (D15)

1. A backend file changed; the Stop hook runs `dotnet test --solution ReqMapper.slnx`
   (`.claude/hooks/verify-on-stop.mjs`, unchanged).
2. Domain, Application, Agents, Architecture tests and the non-database Infrastructure tests
   pass: they never open a connection.
3. The first database test class in each of the two database assemblies calls
   `TestPostgresServer.EnsureReachableAsync()`. The connection is refused at once; the result
   is cached for the process, so later classes fail immediately without trying again.
4. Every database test fails with the same text, which starts with "Database tests failed" so
   the hook's summary (it keeps lines matching `fail|error`) shows it:
   `Database tests failed: PostgreSQL is not reachable at 127.0.0.1:5432. Start PostgreSQL: docker compose up -d --wait`.
5. The hook blocks the turn with that output. Starting the server and ending the turn again
   turns it green; after three failed attempts the hook hands the problem to the user. Nothing
   is skipped.

## 5. Tests

New test projects (same csproj shape as the existing ones, added to `ReqMapper.slnx`):
`ReqMapper.Domain.Tests`, `ReqMapper.Application.Tests`, `ReqMapper.Infrastructure.Tests`,
`ReqMapper.Agents.Abstractions.Tests`; and one test-support library (D15, ADR 0019).

### The test database (D15)

**Which projects need PostgreSQL**: only `ReqMapper.Infrastructure.Tests` (the classes marked
"database" below) and `ReqMapper.Api.IntegrationTests` (every class, because host start runs
`DatabaseInitializer`). Domain, Application, Agents.Abstractions and Architecture tests, and
every other Infrastructure test, never open a connection. `OwnershipModelTests` and
`MigrationTests` build a context with `UseNpgsql(...)` but only read the model, which needs no
server.

`tests/ReqMapper.Testing.Database` (class library, `IsTestProject` false, no xUnit; references
`Npgsql` only; referenced by both database test projects):
- `TestPostgresServer`: the server's admin connection string, from the
  `REQMAPPER_TEST_POSTGRES` environment variable (a full Npgsql connection string) or, when it
  is unset, the dev compose server (`Host=127.0.0.1;Port=5432;Username=reqmapper;Password=reqmapper-dev-only;Database=postgres`).
  `EnsureReachableAsync(CancellationToken)` opens one connection **once per process** (a cached
  `Lazy<Task>`) and on failure throws `InvalidOperationException` with the §4.5 message (or, for
  a rejected login, "Database tests failed: PostgreSQL at ... rejected user 'reqmapper'. Check
  REQMAPPER_TEST_POSTGRES or compose.yaml.").
- `TestDatabase` (`IAsyncDisposable`): `CreateAsync(CancellationToken)` ensures the server is
  reachable, then `CREATE DATABASE "reqmapper_test_<12 hex chars>"` (random, so parallel classes,
  the two parallel assemblies and two concurrent runs never collide) and exposes its
  `ConnectionString`. `DisposeAsync` clears that pool and runs
  `DROP DATABASE IF EXISTS ... WITH (FORCE)`. The database is **empty**: callers migrate it, so
  `DatabaseInitializerTests` can test a brand-new database.

**Isolation and cost**:
- Between classes: separate databases. Tests inside one class run sequentially (xUnit v3) and
  share that class's database; each test creates its own data under a **fresh `UserId`**, so the
  owner filter keeps tests from seeing each other's rows, with no cleanup between tests.
- `DatabaseInitializerTests` needs a new database per case: each test creates its own
  `TestDatabase`.
- Migrations: Infrastructure fixtures call `MigrateAsync` once per class; in Api tests the
  app's own `DatabaseInitializer` migrates (the real startup path). About 15 small migrations per
  run on Day 1. If that grows slow on later days, migrate a template database once per run and
  `CREATE DATABASE ... TEMPLATE`; not built now.
- A crashed run can leave `reqmapper_test_*` databases; they are harmless, and
  `docker compose down -v` removes them.

Infrastructure.Tests: `Persistence/PostgresDatabaseFixture` (class fixture, `IAsyncLifetime`):
a `TestDatabase` migrated with `MigrateAsync`, plus a factory for contexts with a given owner.
Api.IntegrationTests: `ReqMapperApiFactory` (`WebApplicationFactory<Program>`, `IAsyncLifetime`)
creates a `TestDatabase` in `InitializeAsync` and sets `Persistence:ConnectionString` to it.

### Domain.Tests
- `SkillNameTests`: `C#` and ` c# ` same key; `ASP.NET  Core` and `asp.net core` same key; tabs
  and non-breaking spaces collapse; composed and decomposed `é` same key; `C#` ≠ `C`, `.NET` ≠
  `NET`, `Java` ≠ `JavaScript`; display name keeps the typed casing; empty, whitespace, 60 and 61
  characters.
- `WeeklyCapacityTests`: −1, 0 rejected; 0.5, 40, 60 accepted; 60.01 and 61 rejected; uses the
  policy's maximum, not a constant. Decimals (D16): 37.5, 37.25 and 0.01 accepted; `37.500m`
  (scale 3, two significant decimals) accepted; 37.125 and 0.001 rejected with only
  `WeeklyCapacityTooPrecise`, target `WeeklyCapacityHours`, message naming
  `MaxWeeklyCapacityDecimalPlaces`; combined with the range rule: 60.125 (maximum 60) and
  −0.125 each return both `WeeklyCapacityOutOfRange` and `WeeklyCapacityTooPrecise`, in that
  order, both on `WeeklyCapacityHours`.
- `ProficiencyTests`: 0 and 6 rejected; 1 and 5 accepted; the error message names
  `Minimum` and `Maximum`.
- `WeeklyCapacityPolicyTests`: default above maximum, zero or negative values throw; a default
  or maximum with three decimals (37.125) throws.
- `TeamMemberProfileTests`: valid profile; empty or whitespace name; 100 and 101 characters; no
  skills; 30 and 31 skills; duplicate after normalisation targets the later index; several errors
  are returned together; every validation error has a `Target` (D11). Fractional hours (37.5,
  37.25) are accepted; 37.125 with an empty name returns `WeeklyCapacityTooPrecise` and
  `NameRequired` together.
- `TeamMemberTests`: owner set at creation and unchanged by `Update`; `Update` replaces skills in
  the given order.
- `UserIdTests`, `MemberIdTests`: empty GUID rejected; `New()` is not empty.

### Application.Tests (ports substituted with NSubstitute; real domain objects)
- `AddTeamMemberHandlerTests`: absent capacity → 40 (AC 2); explicit capacity kept; owner is
  `ICurrentUser.Id` (AC 11); each validation error returned and `Add`/`SaveChangesAsync` not
  called (AC 4, 5, 6).
- `UpdateTeamMemberHandlerTests`: success replaces values (AC 3); not found; invalid input saves
  nothing (AC 4).
- `DeleteTeamMemberHandlerTests`: removes and saves; not found.
- `ListTeamMembersHandlerTests`: ordered by name case-insensitively, then ID.
- `AddTeamMemberHandlerTests` also: a second member with an existing name is added (names may
  repeat).
- `GetTeamMemberHandlerTests`, `GetTeamMemberRulesHandlerTests` (40, 60, the decimals limit
  equals `ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces`, and the proficiency bounds equal
  `Proficiency.Minimum` / `Maximum`).
- `AddTeamMemberHandlerTests` and `UpdateTeamMemberHandlerTests` also: 37.125 h returns
  `WeeklyCapacityTooPrecise` and nothing is saved.
- `GetLlmEndpointStatusHandlerTests`: one reason per failure kind (401 message names the key
  setting); `NotConfigured` gives an empty list; items ordered by name (AC 8).

### Infrastructure.Tests (PostgreSQL test database per class for the "database" classes, `MigrateAsync`)
- `Persistence/OwnershipFilterTests` (database; AC 11, ADR 0012): two contexts with two owners
  on one database in one test; list, find and delete of owner A's member from owner B's context
  see nothing.
- `Persistence/OwnershipModelTests` (no server): every non-owned entity type in the EF model has
  an `OwnerId` property, an index on it and the `"Owner"` query filter (the ADR 0012
  enforcement, checked on the real Npgsql model).
- `Persistence/MigrationTests` (no server): `HasPendingModelChanges()` is false (the snapshot
  matches the model).
- `Persistence/TeamMemberConfigurationTests` (no server, reads the Npgsql model): the
  `WeeklyCapacityHours` column type is `numeric(5,2)` and its scale equals
  `ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces` (D16).
- `Persistence/TeamMemberRepositoryTests` (database): round trip with skills in entry order
  (from `Position`), also after an update that reorders them; update removes a skill row; 37.5
  and 37.25 hours come back equal (as `decimal`); 168 hours under a 168 h policy round-trips
  (the column fits the highest configurable maximum, D16); the unique (member, key) index rejects a duplicate written
  around the domain (`PostgresException` SQLSTATE `23505`).
- `Persistence/DatabaseInitializerTests` (database, one `TestDatabase` per test; AC 1): empty
  database → 9 members; a database that already exists but has no migrations (as compose leaves
  it) → 9 members; second start → still 9; all deleted then restart → 0; `SeedSampleTeam` false
  → 0; a connection string to a closed port → the D14 exception, message names host and port
  and `docker compose up -d --wait`.
- `Persistence/DatabaseConnectionFailureTests` (no server): a socket failure gives the
  "not reachable" text; SQLSTATE `28P01` gives the "rejected the login" text; the password from
  the connection string never appears in either.
- `Persistence/PersistenceOptionsValidatorTests` (no server): missing, blank, unparsable, no
  `Host`, no `Database` each fail naming `Persistence:ConnectionString`; the value is never in
  the message.
- `Persistence/SampleTeamTests`: 8–10 profiles, all valid, each with at least two skills.
- `Ownership/SingleUserCurrentUserTests`, `Planning/PlanningPolicyOptionsValidatorTests`
  (each rule, message names the setting; a default or maximum of 37.125 fails, D16).
- `Ai/LlmOptionsValidatorTests` (AC 9): empty is valid (not configured); endpoints without
  `Default`; `Default` without endpoints; missing and blank `ApiKey`; missing and non-http
  `BaseUrl`; missing model; unknown endpoint in `Default`, an agent route and a fallback;
  unknown agent name; an agent that requires tool calling with no `ToolCalling` endpoint in its
  chain; resilience and probe-timeout boundaries. Every message contains its setting path and
  never the key value.
- `Ai/LlmOptionsBindingTests`: the §3.5 example binds with `Fallbacks` in order; absent
  `Resilience` gives 2 and 120 s.
- `Ai/LlmEndpointRegistryTests` (fake `HttpMessageHandler`): base URL, model and
  `Authorization` header reach the handler; 503 then 200 succeeds within the retry budget.
- `Ai/FallbackChatClientTests`: the skill §8 list (transient codes, connection error, attempt
  timeout move on; 401, 403, 400, 404, 422 and cancellation do not; blank-content retries;
  tool-calling skip and the clear error; last error thrown; no fallback after the first
  streamed update).
- `Ai/LlmRegistrationTests`: agent with a route gets its own keyed client; others get the
  default; logging and OpenTelemetry wrap the fallback client once; not configured registers no
  `IChatClient`.
- `Ai/LlmEndpointProbeTests` (AC 8, 10, `FakeTimeProvider`): one request per endpoint even when
  several routes share it; reachable, timeout, 401, 503 and connection failure each cached by
  name; host start completes while a probe is still blocked; the capturing logger and the cache
  never contain the key.
- `Ai/LlmEndpointHealthCheckTests`: healthy, degraded, unhealthy and "probe not finished" from a
  pre-filled cache; repeated checks send nothing to the handler.

### Agents.Abstractions.Tests
- `AgentCatalogTests`: one descriptor per `AgentNames` constant, no duplicates; tool calling
  exactly for the three agents; external tools exactly for the two.

### Api.IntegrationTests (`ReqMapperApiFactory`: a PostgreSQL test database per class, test configuration)
- `Startup/DevelopmentDatabaseSettingsTests`: the `Persistence:ConnectionString` in
  `appsettings.Development.json` has the same host, port, user and password as
  `TestPostgresServer`'s default, so the two dev copies cannot drift (`compose.yaml` is the
  third copy, kept in step by review).
- `ResourcePool/TeamMemberEndpointsTests`:
  - new database lists the 9 samples (AC 1);
  - `POST` without capacity → `201`, `Location`, 40 h, and listed (AC 2);
  - `PUT` then `GET` from a new client shows the new skills and capacity (AC 3);
  - capacity 0 and 61 → `400` with `errors.weeklyCapacityHours`, and the list is unchanged
    (AC 4);
  - proficiency 6, empty name, no skills → `400` with `skills[0].proficiency`, `name`, `skills`
    (AC 5);
  - `C#` + ` c# ` → `400` with `skills[1].name` (AC 6);
  - `DELETE` → `204`, then gone from the list and `GET` by ID is `404`; unknown ID → `404` (AC 7);
  - malformed JSON → `400` ProblemDetails;
  - `POST` with 37.5 h and with 37.25 h → `201` and the same number returned; two members with
    the same name both listed;
  - `POST` with 37.125 h → `400` with `errors.weeklyCapacityHours` = ["Weekly capacity can have
    at most 2 decimal places."], nothing saved; 60.125 h → `400` with both messages under
    `weeklyCapacityHours`, range first (D16).
- `ResourcePool/TeamMemberRulesEndpointTests`: 40, 60, 2, 1 and 5 under the camelCase names.
- `Http/ResultHttpMappingTests`: `Skills[1].Proficiency` → `skills[1].proficiency`,
  `WeeklyCapacityHours` → `weeklyCapacityHours`, `Skills` → `skills`; two errors on one target
  give one key with both messages; `NotFound` → `404` ProblemDetails (D11).
- `Integrations/LlmEndpointStatusEndpointTests` (fake primary handler for the `"Llm"` client):
  not configured → `NotConfigured`; Gemini 200 and DeepSeek 503 → app starts, one `Reachable`,
  one `Unreachable` with its reason; the response body does not contain either test key
  (AC 8, 10).
- `Startup/LlmConfigurationStartupTests`: missing key, missing base URL and an agent naming an
  unknown endpoint each make host start throw `OptionsValidationException` naming the setting
  (AC 9).
- `HealthEndpointTests` (existing): moved onto `ReqMapperApiFactory` so it uses its own test
  database, not the dev one; still `Healthy` when not configured.

### ArchitectureTests
- `DependencyRuleTests`: `OpenAI` and `Microsoft.Extensions.AI.OpenAI` are referenced only by
  Infrastructure, and no `OpenAI` type is used in `src/Agents/**`, Domain, Application or Api
  (ADR 0010); the Api uses no `Microsoft.EntityFrameworkCore` type (the Design package is
  design-time only); `Agents_library_does_not_depend_on_any_host_framework` forbids `Npgsql`
  in place of `Microsoft.Data.Sqlite` (ADR 0019); the Api, Application and Domain use no
  `Npgsql` type; the allow-list lets the Api reference the Domain, and
  `Api_uses_only_the_Result_types_of_the_Domain` fails if an Api type uses a Domain type
  outside `ReqMapper.Domain.Results` (ADR 0021).

### Frontend (Vitest)
- `resource-pool-api.service.spec.ts`: each call's method, URL and body (`HttpTestingController`).
- `resource-pool.store.spec.ts`: load keeps the API order; add appends at the end without
  sorting; update replaces in place; delete removes (D12); a `400` keeps the list and exposes
  field errors keyed as the API sends them.
- `team-member-form.component.spec.ts`: capacity pre-filled with the rules' default (AC 2);
  the hours hint comes from `maximumWeeklyCapacityHours` and `maximumWeeklyCapacityDecimalPlaces`
  (2 gives "at most 2 decimal places", 1 gives "at most 1 decimal place", 0 gives "whole hours
  only", D16); the hours input has no `step`, `min` or `max` attribute; a `400` for 37.125 shows
  its message under the hours field;
  proficiency options and hint built from `minimumProficiency`..`maximumProficiency` (a test
  with 1..3 shows three options, D10); Cancel and Escape on a changed form close it with no
  prompt and no request;
  add and remove skill rows; server errors shown under the matching field and row (AC 4, 5, 6);
  labelled controls; the default `40.00` pre-fills "40".
- Hours formatter spec (the shared shortest-form formatter in `features/resource-pool/`, D16):
  40 and `40.00` give "40", 37.5 and `37.50` give "37.5", 37.25 gives "37.25", 0 gives "0";
  never rounds (37.125 gives "37.125") and uses "." whatever the browser locale.
- `team-member-list.component.spec.ts`: renders names, hours ("40 h per week", "37.5"), skills
  with proficiency; empty state.
- `resource-pool-page.component.spec.ts`: delete asks for confirmation; cancel keeps the member;
  confirm calls `DELETE` and the row disappears (AC 7).
- `shared/ui/*` specs: confirm dialog keyboard handling (Escape cancels, focus returns), field
  error text linked with `aria-describedby`.

### Acceptance criteria → tests

| AC | Tests |
|---|---|
| 1 | `DatabaseInitializerTests` (including a compose-created empty database), `SampleTeamTests`, `TeamMemberEndpointsTests` (samples) |
| 2 | `AddTeamMemberHandlerTests`, `TeamMemberEndpointsTests` (`POST` without capacity), form spec |
| 3 | `UpdateTeamMemberHandlerTests`, `TeamMemberRepositoryTests`, `TeamMemberEndpointsTests` (`PUT` then `GET`), store spec |
| 4 | `WeeklyCapacityTests` (range and decimals, D16), handler tests, `TeamMemberEndpointsTests` (0, 61, 37.125, 60.125), `TeamMemberConfigurationTests`, form spec |
| 5 | `ProficiencyTests`, `TeamMemberProfileTests`, `TeamMemberEndpointsTests`, form spec |
| 6 | `SkillNameTests`, `TeamMemberProfileTests`, `TeamMemberRepositoryTests` (index), `TeamMemberEndpointsTests` |
| 7 | `DeleteTeamMemberHandlerTests`, `TeamMemberEndpointsTests` (`DELETE`), page spec |
| 8 | `LlmEndpointProbeTests`, `GetLlmEndpointStatusHandlerTests`, `LlmEndpointStatusEndpointTests` |
| 9 | `LlmOptionsValidatorTests`, `PlanningPolicyOptionsValidatorTests`, `PersistenceOptionsValidatorTests`, `LlmConfigurationStartupTests` |
| 10 | `LlmEndpointProbeTests` (start not blocked), `LlmEndpointStatusEndpointTests`, `LlmEndpointHealthCheckTests` |
| 11 | `OwnershipFilterTests`, `OwnershipModelTests`, `AddTeamMemberHandlerTests` (owner) |

## 6. Work breakdown (ordered; each step reviewable alone)

0. [ux-designer · define-design-system] `docs/ux/design-system.md`: tokens (colour, type,
   spacing), button, text and number field with error text, list or table, dialog, empty,
   loading and error states, focus and keyboard rules. Before gate 1 (UI work).
1. [ux-designer · design-user-flow / create-wireframe] `docs/ux/resource-pool.md`: list, add
   and edit form with skill rows, per-field and per-row validation from the API's `errors` keys,
   delete confirmation, empty state for a pool with no members. Fields from §3.6; gaps come back
   into §3. Before gate 1.
2. [backend-dev · add-domain-model] Domain `Results/`, `Ownership/UserId`, `ResourcePool/`
   types and `ResourcePoolErrors`; `ReqMapper.Domain.Tests`. (AC 4, 5, 6, 11)
3. [ai-agent-engineer · add-maf-agent] `AgentNames`, `AgentDescriptor`, `AgentCatalog` in
   Abstractions (XML docs); `ReqMapper.Agents.Abstractions.Tests`. Parallel with 2. (AC 9)
4. [backend-dev · add-use-case] `ICurrentUser`, `ITeamMemberRepository`, the six ResourcePool
   use cases, DTOs, mappings, registration; `ReqMapper.Application.Tests`. After 2.
   (AC 2–7, 11)
5. [backend-dev · add-persistence] Packages (`Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4 in
   Infrastructure and `Npgsql` 10.0.4 pinned in `Directory.Packages.props`, Design in the Api
   with `PrivateAssets="all"`, `dotnet-ef` local tool manifest, the Microsoft.Extensions.*
   packages); `compose.yaml` at the repository root (§3.5); `OwnershipOptions` +
   `SingleUserCurrentUser`; `PlanningPolicyOptions` + validator + `WeeklyCapacityPolicy`
   registration; `PersistenceOptions` + validator (Npgsql rules); `ReqMapperDbContext` with the
   named owner filter, `UseNpgsql`; configuration with the §2 column types and `Position`;
   repository; `InitialResourcePool` migration for PostgreSQL; `DatabaseInitializer` (D5, D14),
   `DatabaseConnectionFailure`, `SampleTeamSeeder`, `SampleTeam`; checked-in settings except
   `Llm` (§3.5); `tests/ReqMapper.Testing.Database` added to `ReqMapper.slnx`;
   `ReqMapper.Infrastructure.Tests` (persistence part, `PostgresDatabaseFixture`); the "Api uses
   no EF Core types" rule and the `Npgsql` rules in `DependencyRuleTests`; README "Run it"
   (Docker Desktop prerequisite, `docker compose up -d --wait`) and its tech-stack line. After 4.
   (AC 1, 3, 6, 9, 11)
6. [backend-dev · add-api-endpoint] `ResourcePoolEndpoints`, `ResultHttpMapping`, string enums,
   `ReqMapperApiFactory`, `HealthEndpointTests` moved onto it, `TeamMemberEndpointsTests`,
   `TeamMemberRulesEndpointTests`, `ResultHttpMappingTests`. After 5. (AC 1–7)
   *Added during the build (2026-11-27):* `Http/BadHttpRequestExceptionHandler`, an
   `IExceptionHandler` registered in the Api. Without it, `UseExceptionHandler` turned the
   framework's `BadHttpRequestException` (malformed JSON, wrong content type) into a `500`; the
   handler keeps the exception's own status (`400`) and writes it as ProblemDetails, so §3.4's
   "`400` malformed JSON (framework)" row holds. *Also found:* the endpoints read the Domain's
   `Result` types, which the layer table did not allow for the Api; the fix is
   [ADR 0021](../adr/0021-api-may-use-the-domain-result-types.md) (Accepted 2026-11-28): the
   Api may use the `ReqMapper.Domain.Results` namespace and nothing else from the Domain.
7. [backend-dev · add-api-endpoint] `Integrations/ILlmEndpointStatusReader` and its records,
   `GetLlmEndpointStatusHandler` with the reason texts, `IntegrationsEndpoints`; handler unit
   tests (the reader substituted). Parallel with 5–6. (AC 8)
8. [ai-agent-engineer · configure-llm-provider] `Infrastructure/Ai/`: packages (`OpenAI` 2.15.0,
   `Microsoft.Extensions.AI` and `.OpenAI` 10.11.1, pinned centrally), options + validator with
   D1, registry over the named `"Llm"` `HttpClient`, `FallbackChatClient`, keyed and default
   clients, `AddReqMapperLlm()` in `Program`, `dotnet user-secrets init` for the Api, probe,
   cache (implements step 7's port), health check; `Llm` checked-in settings,
   `docs/setup/llm-user-secrets.example.json`, the README "Run it" key setup; Infrastructure `Ai/`
   tests, `LlmEndpointStatusEndpointTests`, `LlmConfigurationStartupTests`; the OpenAI placement
   rules in `DependencyRuleTests`; align the `configure-llm-provider` skill text with ADR 0017
   (§1 optional `Default`, §6 where values live) if the scrum-master confirms this agent may edit
   its own skill. After 3 and 7. (AC 8, 9, 10)
9. [frontend-dev · build-ui-component] Design tokens in `styles.scss`, `core/layout` shell,
   `core/http/problem-details.ts`, `shared/ui` components from step 0, with specs. After 0;
   parallel with 2–8.
10. [frontend-dev · add-angular-feature] `features/resource-pool` (routes, API service, signal
    store, page, list, form, skill rows editor) from §3.6 and step 1, with specs; default route.
    After 1 and 9; runs against §3.4, so it can start before step 6 lands. (AC 1–7, UI)
11. [test-engineer · write-backend-tests / write-frontend-tests] Check every row of the §5 AC
    table exists and passes; fill gaps (boundaries, ProblemDetails shapes, keyboard paths).
    After 6, 8, 10.
12. [docs-sync · update-codebase-tour / update-adr-index] Codebase tour: ownership filter
    (`ReqMapperDbContext`), `TeamMemberProfile` and `SkillName`, `Infrastructure/Ai/`, the probe,
    the Resource Pool feature; ADR index row for 0017 (Accepted, done in step 13).
13. [solution-architect · write-adr] **Done at gate 1 (2026-11-27)**: ADR 0017 Accepted and its
    index row updated; `docs/architecture.md` has the "not configured" rule in "LLM endpoints",
    the Day 1 structure (Resource Pool request flow, `Result` in the Domain, the startup probe)
    and an ADR 0017 row in the cross-cutting table.

14. [solution-architect · write-adr] **Done (2026-11-27)**: ADR 0019 written, then Accepted
    (2026-11-27) with ADR 0018, both index rows updated; ADR 0011 marked superseded in part;
    notes in ADR 0016 (Proposed) and `vector-search.md`; blueprint tech stack and NFR-6;
    `docs/architecture.md` "Database"; package evaluation updated; D16 recorded in this plan.
15. [ux-designer · create-wireframe] `docs/ux/resource-pool.md`: the hours field's decimals
    hint from `maximumWeeklyCapacityDecimalPlaces` (no `step`), shortest-form hours display, and the
    `WeeklyCapacityTooPrecise` message in the error copy (D16). Before step 10's form changes.

Review (code-reviewer, plus ux-review for steps 9–10) and the sprint review follow the
`feature-workflow` skill and are not listed as build steps.

### Step 5 rework: SQLite → PostgreSQL (for re-briefing backend-dev)

**Stays valid** (no change, or only the comment text):
- `Ownership/` (`OwnershipOptions`, validator, `SingleUserCurrentUser`).
- `Planning/` (`PlanningPolicyOptions`, validator, `WeeklyCapacityPolicy` registration).
- `PersistenceOptions` (shape and section; its doc comment changes from "SQLite connection
  string" to "Npgsql connection string").
- `ReqMapperDbContext` and the named `"Owner"` filter (provider-neutral).
- `TeamMemberConfiguration`: conversions, `OwnerId` index, max lengths, `OwnsMany`, unique
  (member, key) index. *Changes*: delete the "SQLite has no decimal type" comment, add
  `HasPrecision` (`numeric(5,2)`, D16) on hours and the `Position` column.
- `TeamMemberRepository`, `SampleTeamSeeder`, `SampleTeam`, and `DatabaseInitializer`'s
  migrate-then-seed flow and its D5 signal (empty `GetAppliedMigrationsAsync()`), which already
  works on PostgreSQL. *Adds*: the D14 translation through `DatabaseConnectionFailure`.
- `dotnet-ef` tool manifest, the Design package in the Api, test classes and their behaviours.

**Must be redone**:
- Provider package: remove `Microsoft.EntityFrameworkCore.Sqlite` from `Directory.Packages.props`,
  `ReqMapper.Infrastructure.csproj` and `ReqMapper.Infrastructure.Tests.csproj`; add
  `Npgsql.EntityFrameworkCore.PostgreSQL` and `Npgsql` 10.0.4; `UseSqlite` → `UseNpgsql`.
- Delete `Persistence/DatabaseLocation.cs` and its registration/use (SQLite file path logic).
- `PersistenceOptionsValidator`: add the parse, `Host` and `Database` checks and the new message.
- Migration: delete any SQLite-generated `InitialResourcePool` and its snapshot and regenerate
  (never hand-edit); `MigrationTests` must stay green.
- Test fixtures: replace every SQLite in-memory connection with `TestDatabase` /
  `PostgresDatabaseFixture`; add `tests/ReqMapper.Testing.Database`; fresh `UserId` per test.
- Connection string and settings: none in `appsettings.json`; the dev string in
  `appsettings.Development.json`; `compose.yaml`.
- `DependencyRuleTests`: `"Microsoft.Data.Sqlite"` → `"Npgsql"` in the agents-library rule.
- New tests: `DatabaseConnectionFailureTests`, `PersistenceOptionsValidatorTests`,
  `DevelopmentDatabaseSettingsTests`, the extra `DatabaseInitializerTests` and repository cases.
- README "Run it" and tech stack (outside `docs/`, so backend-dev edits it in this step).

**Two-decimal hours (D16), added to the rework** (all backend-dev; do these before the
migration is regenerated, so it is generated once with `numeric(5,2)`):
- Domain (`add-domain-model`, revisits step 2): `ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces = 2`;
  `ResourcePoolErrors.WeeklyCapacityTooPrecise()` (code, message, target in §3.3);
  `WeeklyCapacity.Create` runs the range and the decimals rules and returns every failure;
  `WeeklyCapacityPolicy` constructor guard; the D16 cases in `WeeklyCapacityTests`,
  `WeeklyCapacityPolicyTests` and `TeamMemberProfileTests`.
- Application (`add-use-case`, revisits step 4): `TeamMemberRulesResponse.MaximumWeeklyCapacityDecimalPlaces`
  and the handler and test cases.
- Infrastructure: `PlanningPolicyOptionsValidator` decimals rule; `TeamMemberConfiguration`
  `HasPrecision(5, 2)` through the two named constants (`WeeklyCapacityHoursPrecision` and
  `ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces`; never `HasColumnType("numeric")`);
  `TeamMemberConfigurationTests`; the repository cases in §5.
- Api tests in step 6: the 37.25, 37.125 and 60.125 cases and the rules endpoint value.
- frontend-dev in step 10 (`add-angular-feature`): the `TeamMemberRules` field, the hours hint
  (no `step`), the shortest-form hours formatter, the form and formatter spec cases; after step 15.

## 7. Risks and open questions

### Risks
- **EF tooling placement.** `dotnet ef` needs the Design package in the startup project (Api).
  Mitigation: `PrivateAssets="all"` and an architecture rule that the Api uses no EF type. The
  `add-persistence` skill text ("Infrastructure only") should be aligned.
- **Skill texts disagree with this plan**: `add-use-case` puts `Result` in `Application/Common/`
  (D3); `configure-llm-provider` §1 and §6 (D1). Someone allowed to edit `.claude/skills/` must
  align them with this change, or the next feature will follow the old text.
- **Probe cost and quota.** One tiny completion per endpoint per start; `dotnet watch` restarts
  repeat it. Gemini free-tier request quotas count it. Thinking models may spend the small token
  budget and return blank content; that still counts as reachable (HTTP success).
- **The probe checks only each endpoint's default `Model`**, not per-route model overrides; a
  wrong override shows up at its first call (Day 2+), with the endpoint and model in the log.
- **Global query filter is invisible in repository code.** Mitigation: codebase tour entry,
  `OwnershipModelTests`, review item "no `IgnoreQueryFilters()`".
- **Seeding only on the first migration**: if seeding fails after the migration, the samples
  never come; `docker compose down -v` (or `dotnet ef database drop`) starts over (logged with
  that hint). Two API instances starting at once on a new database could both see "no
  migrations" before EF's migration lock; v1 runs one instance, and the "owner has no members"
  check narrows it further.
- **Docker Desktop is now a prerequisite** for running the app and for `dotnet test` (D13,
  D15). Without it, every database test fails with the §4.5 message; the Stop hook blocks the
  turn until the server runs. Agents that end a backend turn need the server started.
- **Three copies of the dev credentials** (`compose.yaml`, `appsettings.Development.json`,
  `TestPostgresServer`): two are checked by `DevelopmentDatabaseSettingsTests`; `compose.yaml`
  by review.
- **Port 5432 already taken** by a locally installed PostgreSQL: set
  `REQMAPPER_POSTGRES_PORT`, then override `Persistence:ConnectionString` (user secrets) and
  `REQMAPPER_TEST_POSTGRES`.
- **Leftover test databases** after a killed run; harmless, removed by `docker compose down -v`.
- **Later timestamps** (Day 2+): Npgsql maps `DateTimeOffset` to `timestamptz` and accepts only
  offset 0; values from `TimeProvider.GetUtcNow()` already are.
- **Day 2 must handle "not configured"** for the Skill Alias Suggester (ADR 0017), and the
  `Unhealthy` → `503` on `/health` when no default endpoint answers may surprise anyone using
  `/health` as a liveness probe (ADR 0010 behaviour, kept).

### Resolved questions (user, gate 1, 2026-11-27)
1. **D1 / ADR 0017 accepted**: all LLM endpoint settings (`Llm:Endpoints`, `Llm:Default`,
   `Llm:Agents`) live in user secrets, from the checked-in example; a clone without keys starts
   and shows `NotConfigured`.
2. **Two members may share a name.** No uniqueness rule on `Name`, in the Domain or the
   database; Day 7's What-If chat asks which one is meant.
3. **Weekly hours may be fractional** (for example 37.5), above 0 up to the maximum, with at
   most two decimals (refined after gate 1, see 9).
4. **The 9 sample profiles in §2 are approved as designed** (Rahul for What-If, `.NET` vs `C#`
   for aliases, no `Go` for the gap demo).
5. **The user role is the delivery manager** (as in §1 and the UX spec).
6. **Cancel or Escape on a changed add or edit form closes it without asking**; the draft is
   discarded (UX spec Q4). No "discard changes?" dialog.

Contract gaps raised by the UX designer (G1–G3) are decided in D10–D12 (§1) and applied in §3.

### Resolved questions (user, after gate 1, 2026-11-27)
7. **ADR 0019 and D13–D15 approved as written**, including the dev-only password in
   `appsettings.Development.json`, one database per test class, and "the API does not start
   without the database". ADR 0019 is Accepted.
8. **ADR 0018 approved** (attribute selectors for components on native elements). Accepted.
9. **Weekly hours take at most two decimals** (D16): 37.5 and 37.25 are valid, 37.125 is
   rejected with `ResourcePool.WeeklyCapacityTooPrecise`. The column is `numeric(5,2)`.
10. **The team instruction files that still mention SQLite may be updated** (the list at the
    end of §8). They are outside `docs/`, so the scrum-master routes each to the agent allowed
    to edit it.

### Open questions
None.

## 8. ADRs and evaluations written
- [docs/adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md](../adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md) (Accepted 2026-11-27), indexed in `docs/adr/README.md`.
- [docs/adr/0019-postgresql-on-localhost-for-the-app-database.md](../adr/0019-postgresql-on-localhost-for-the-app-database.md)
  (Accepted 2026-11-27), indexed; supersedes ADR 0011 in part (job state store).
- [docs/adr/0018-attribute-selectors-for-components-on-native-elements.md](../adr/0018-attribute-selectors-for-components-on-native-elements.md)
  (Accepted 2026-11-27), indexed.
- [docs/adr/0021-api-may-use-the-domain-result-types.md](../adr/0021-api-may-use-the-domain-result-types.md)
  (proposed 2026-11-27 in step 6, Accepted 2026-11-28), indexed: the Api may reference the Domain, limited to
  `ReqMapper.Domain.Results`. D3 implied this reference; the layer table did not allow it.
- [docs/dependencies/day1-foundation-packages.md](../dependencies/day1-foundation-packages.md):
  `Npgsql.EntityFrameworkCore.PostgreSQL` and `Npgsql` 10.0.4, the `postgres:18` image, EF Core
  Design, `dotnet-ef`, `Microsoft.Extensions.AI` 10.11.1, the Microsoft.Extensions.* platform
  packages, `Microsoft.Extensions.TimeProvider.Testing` (EF Core Sqlite withdrawn).
- Version notes added to [openai-compatible-client.md](../dependencies/openai-compatible-client.md)
  and [agent-framework-workflows.md](../dependencies/agent-framework-workflows.md) (D9).

No other ADR is needed (0021 was added during the build): ownership (0012), skill normalisation (0013), endpoints and probe
(0010), minimal APIs and `Result` (0005) already cover the rest.

Rule and skill texts that still name SQLite (outside `docs/`, so not edited here; the user
permitted their update on 2026-11-27, route each to its owner): `.claude/rules/testing.md` (line "fresh SQLite in-memory database per test
class"), `.claude/rules/agent-framework.md` ("no SQLite" in the library),
`.claude/rules/architecture.md` (third-party placement: add the `Npgsql*` rule),
`.claude/agents/backend-dev.md` (description), `.claude/skills/add-persistence/SKILL.md`
(description, §1 packages, §2 default connection string, §5 seed signal wording, §7 tests),
`.claude/skills/write-backend-tests/SKILL.md` (description and the Infrastructure row),
`CLAUDE.md` (repository map), `README.md` (step 5).
