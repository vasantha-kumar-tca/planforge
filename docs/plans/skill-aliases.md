# Plan: skill alias groups and pool skill counts (Day 2)

Branch `feat/skill-aliases`. ADRs: [0013](../adr/0013-confirmed-skill-aliases-for-matching.md),
[0017](../adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md),
[0023](../adr/0023-application-calls-on-demand-library-facades.md) (new, Proposed).
**Prerequisite:** Day 1 step 8, the LLM provider ([Day 1 plan](day1-foundation.md) §6), is
built on its own branch and merged first.

## 1. Goal

The delivery manager asks the assistant which free-text skills mean the same thing, then
confirms, edits or rejects each suggestion, or creates a group by hand. Confirmed groups make the
matcher and the pool skill counts treat `C#`, `ASP.NET Core` and `.NET` as one skill. Done: AC1–10
pass; on the seeded team `.NET` shows 1 holder (Priya), and 3 (Rahul, Tomás, Priya) after
confirming "C#, ASP.NET Core ≈ .NET".

## 2. Design

**Domain** (`SkillAliases/`)
- `SkillAliasGroup` aggregate (`Id`, `OwnerId`, `CanonicalName`, `Aliases`, `Status`,
  `CreatedAt`, `UpdatedAt`): `Suggest`, `CreateConfirmed`; `Edit` (Suggested or Confirmed);
  `Confirm`, `Reject` (Suggested only, so a Confirmed group is edited or deleted, never
  rejected). A wrong status gives a Conflict.
- `AliasGroupDefinition.Create(canonical, aliases)` → `Result`: valid `SkillName`s, 1 to
  `SkillAliasLimits.MaxAliases` (20) aliases, no duplicate keys (alias = canonical counts).
- `ConfirmedAliasGroups.EnsureNoOverlap(candidate)`: ignores the candidate's own ID.
- `SkillAliasErrors` (codes `SkillAliases.*`), like `ResourcePoolErrors`.
- `SkillName.ToKey(string)`, extracted from `Create` so normalisation stays in one place.
- `ErrorType.Unavailable` (ADR 0023).

**Agents.Abstractions**: `ISkillHolderCounter`, `ISkillNameNormaliser` (port),
`ISkillAliasSuggester`, records (§3).

**Agents**
- `Matching/SkillMatcher` (internal): a member qualifies through the highest proficiency held
  among the group's confirmed keys. `SkillHolderCounter` is the public facade; overlapping input
  groups throw `ArgumentException` (a host bug).
- `Agents/SkillAliasSuggester/`: facade, internal `AliasProposal`, and `AliasProposalVerifier`:
  aliases must normalise to an input key (the canonical may be new); duplicates removed; groups
  under 2 distinct keys dropped; a key in one group per batch (first wins); drops are counted.
- `AgentStepRunner` (minimal): runs a MAF `ChatClientAgent` (`AgentNames.SkillAliasSuggester`)
  with structured output, validates, repairs up to `MaxRepairAttempts`.
- `AgentChatClientResolver`: keyed client, then unkeyed, else `null` (ADR 0023).
- `Prompts/SkillAliasSuggester.md` via `PromptLibrary`; names in a delimited `<skills>` block as
  untrusted data.
- `ReqMapperAgentsOptions` (`ReqMapperAgents`: `MaxRepairAttempts` 1,
  `MaxSuggestionInputSkills` 200, `PromptOverrides`). `AddReqMapperAgents` uses `TryAdd*` and
  fails at startup without `ISkillNameNormaliser`.
- `Microsoft.Agents.AI` 1.28.0, Agents only, evaluated in
  [agent-framework-workflows.md](../dependencies/agent-framework-workflows.md).

**Application** (`SkillAliases/`)
- Port `ISkillAliasGroupRepository`: `ListAsync`, `FindAsync`, `Add`, `Remove`, `SaveChangesAsync`.
- Handlers: `GetPoolSkills` (counter with `Proficiency.Minimum`), `ListSkillAliasGroups`,
  `CreateConfirmedSkillAliasGroup`, `UpdateSkillAliasGroup`, `DeleteSkillAliasGroup`,
  `ConfirmSkillAliasGroup`, `RejectSkillAliasGroup`, `SuggestSkillAliases` (each `…Handler`).
- Suggest: pending Suggested groups stay. Input = pool skills in no Suggested or Confirmed group;
  under 2 names, no LLM call. Drops proposals touching a confirmed key, matching the key set of a
  Suggested or Rejected group (Rejected are stored to block re-suggestion), or failing domain
  validation. Stores the rest as Suggested; outcomes map to `SkillAliases.*` Unavailable errors.

**Counts** come from the library matcher on every read, never stored, so they are always current
(AC9, AC10) and match Day 4 planning (ADR 0013). Domain counting would duplicate the matcher;
host ports (`IResourcePoolSource`) add a round trip Day 2 does not need.

**Infrastructure**: `SkillAliasGroupConfiguration` (table `SkillAliasGroups`, `Owner` query
filter, index on `OwnerId`; owned `SkillAliasGroupSkills`: `Key`, `DisplayName`, `Role`,
`Position`); `SkillAliasGroupRepository`; generated migration `AddSkillAliasGroups` (ADR 0020);
`Agents/DomainSkillNameNormaliser` → `SkillName.ToKey`; `Ai/StructuredOutputChatClient` (Day 1
D8 deferred it here); options bound with `ValidateOnStart`.

**Api**: `Endpoints/SkillAliases/SkillAliasEndpoints.cs`; `ResultHttpMapping` maps Unavailable →
503 with a `code` extension.

**Web** (`features/resource-pool/`): `skills-panel` (group totals only: one row per confirmed
group, aliases listed by name, and one per ungrouped skill); `alias-suggestions` (Confirm, Edit,
Reject; Rejected groups hidden); `alias-group-form` dialog (create, edit; confirmed groups offer
Edit and Delete); API service and `resource-pool.store.ts`, which reloads `GET /skills` and the
groups after each change.

Patterns: Facade (library entry points), Adapter (normaliser), Verifier (C# check of LLM output).

## 3. Contracts

```csharp
// Abstractions
public interface ISkillNameNormaliser { string ToKey(string skillName); }
public interface ISkillHolderCounter { IReadOnlyList<SkillHolderCount> Count(SkillHolderQuery query); }
public sealed record SkillHolderQuery(IReadOnlyList<PoolMemberSkills> Members,
    IReadOnlyList<ConfirmedAliasGroup> ConfirmedGroups, IReadOnlyList<string> SkillKeys, int MinimumProficiency);
public sealed record PoolMemberSkills(IReadOnlyList<SkillLevel> Skills);
public sealed record SkillLevel(string SkillKey, int Proficiency);
public sealed record ConfirmedAliasGroup(string CanonicalKey, IReadOnlyList<string> SkillKeys);
public sealed record SkillHolderCount(string SkillKey, int HolderCount);
public interface ISkillAliasSuggester {
    Task<AliasSuggestions> SuggestAsync(AliasSuggestionRequest request, CancellationToken cancellationToken); }
public sealed record AliasSuggestionRequest(IReadOnlyList<string> SkillNames);
public sealed record AliasSuggestions(AliasSuggestionOutcome Outcome,
    IReadOnlyList<ProposedAliasGroup> Groups, int DiscardedGroupCount);
public enum AliasSuggestionOutcome { Completed, LlmNotConfigured, LlmUnavailable, InvalidModelResponse }
public sealed record ProposedAliasGroup(string CanonicalName, IReadOnlyList<string> AliasNames);
```

`ConfirmedAliasGroup.SkillKeys` includes the canonical key; `AliasNames` are input display names.

Routes under `/api/resource-pool`; another owner's ID gives 404 (ADR 0012):

| Method and route | Body | Success | Failures |
|---|---|---|---|
| `GET /skills` | – | 200 `PoolSkillsResponse` | – |
| `GET /skill-alias-groups` | – | 200 `SkillAliasGroupResponse[]` (all statuses) | – |
| `POST /skill-alias-groups` | `SkillAliasGroupRequest` | 201 group, Confirmed | 400, 409 overlap |
| `PUT /skill-alias-groups/{id:guid}` | `SkillAliasGroupRequest` | 200 group | 400, 404, 409 overlap or Rejected |
| `DELETE /skill-alias-groups/{id:guid}` | – | 204 | 404 |
| `POST /skill-alias-groups/{id:guid}/confirm` | – | 200 group | 404, 409 overlap or not Suggested |
| `POST /skill-alias-groups/{id:guid}/reject` | – | 200 group | 404, 409 not Suggested |
| `POST /skill-alias-groups/suggestions` | – | 200 `SkillAliasSuggestionsResponse` | 503 |

ProblemDetails beyond validation 400s (camelCase keys, e.g. `aliases[1]`), each with
`extensions.code`:

| Code | Status | Message |
|---|---|---|
| `SkillAliases.SkillAlreadyInConfirmedGroup` | 409 | `'C#' is already in the confirmed group '.NET'.` |
| `SkillAliases.NotSuggested` | 409 | `Only a suggested group can be confirmed or rejected.` |
| `SkillAliases.RejectedGroupNotEditable` | 409 | `A rejected group cannot be edited.` |
| `SkillAliases.GroupNotFound` | 404 | `This alias group no longer exists.` |
| `SkillAliases.LlmNotConfigured` | 503 | `Suggestions need an AI model, and none is configured. You can still create groups by hand.` |
| `SkillAliases.LlmUnavailable` | 503 | `The AI model did not respond. Try again later.` |
| `SkillAliases.InvalidModelResponse` | 503 | `The AI model gave an answer that could not be used. Try again.` |

Angular (`models/skill-alias.model.ts`):

```ts
export type SkillAliasGroupStatus = 'Suggested' | 'Confirmed' | 'Rejected';
export interface SkillAliasGroupRequest { readonly canonicalName: string; readonly aliases: readonly string[]; }
export interface SkillAliasGroup { readonly id: string; readonly canonicalName: string;
  readonly aliases: readonly string[]; readonly status: SkillAliasGroupStatus; }
export interface PoolSkill { readonly name: string; readonly holderCount: number;
  readonly aliasGroupId: string | null; readonly aliases: readonly string[]; }
export interface PoolSkillsResponse { readonly skills: readonly PoolSkill[]; }
export interface SkillAliasSuggestionsResponse { readonly createdGroups: readonly SkillAliasGroup[];
  readonly consideredSkillCount: number; readonly discardedGroupCount: number; }
```

Rows: one per confirmed group (canonical name, aliases, group total) and one per ungrouped key
(ordinal-first display name among holders); sorted by name (`OrdinalIgnoreCase`), then key
(ordinal), so the order is deterministic (AC9).

## 4. Flow

**Main.** "Suggest aliases" → `POST /suggestions` → handler picks skills in no Suggested or
Confirmed group → suggester resolves the client, runs the agent, verifies → handler filters and
saves "C#, ASP.NET Core ≈ .NET" as Suggested, 200, counts unchanged (AC1) → Confirm →
`ConfirmedAliasGroups` check, `Confirm` → store reloads `GET /skills`: `.NET` = 3.

**Failure: no LLM.** Resolver returns `null` → facade returns `LlmNotConfigured` (no exception)
→ 503, `code: SkillAliases.LlmNotConfigured` → panel shows the message; manual create and counts
still work (AC6).

## 5. Tests

| AC | Test (project) |
|---|---|
| 1 | `SuggestSkillAliasesHandler` stores Suggested groups, counts unchanged (Application.Tests); Api test with a fake `ISkillAliasSuggester`. |
| 2 | Api: seed, confirm, `GET /skills` shows `.NET` = 3. |
| 3 | `SkillMatcher`: `C#` at 4 qualifies for `.NET` at minimum 3; at 2 it does not (Agents.Tests). |
| 4 | Matcher and `GetPoolSkillsHandler`: Suggested and Rejected groups change nothing. |
| 5 | `ConfirmedAliasGroups` (Domain.Tests); confirm, create, edit give 409 with the exact message (Application.Tests, Api). |
| 6 | Resolver for keyed-only, unkeyed, neither (Agents.Tests); `ReqMapperApiFactory` without LLM gives 503 and the code (Api); store shows the message (web). |
| 7 | `Edit` a Suggested group, then Confirm, keeps the edited members (Domain, Api). |
| 8 | `SkillName.ToKey`: ` c# ` → `C#`, `C#` ≠ `C` (Domain.Tests); a `C` holder does not count for `C#`. |
| 9 | Counter twice on shuffled input gives identical rows and order. |
| 10 | Api: create, edit, delete a confirmed group; counts rise and fall back. |

Also: suggester with a fake `IChatClient` (delimited prompt; one repair then
`InvalidModelResponse`; exception → `LlmUnavailable`; verifier drops and counts); suggest
handler keeps pending groups and does not resend their skills, drops Rejected matches, caps
input; `Reject` on Confirmed → `NotSuggested`; PostgreSQL repository; `ResultHttpMapping`; MAF
`DependencyRuleTests`; `StructuredOutputChatClient`; Vitest (Rejected hidden, group totals),
store, API service. New project `tests/ReqMapper.Agents.Tests`.

## 6. Work breakdown

0. **ux-designer** · `design-user-flow`, `create-wireframe`: "Skills panel and alias
   suggestions" in `docs/ux/resource-pool.md`. Gate 1.
1. **backend-dev** · `add-domain-model`: SkillAliases domain, `SkillName.ToKey`,
   `ErrorType.Unavailable`.
2. **ai-agent-engineer** · `add-agent-tool`: Abstractions contracts, matcher, counter,
   Agents.Tests project.
3. **ai-agent-engineer** · `configure-llm-provider`: `StructuredOutputChatClient` (D8) on the
   merged step 8 pipeline.
4. **ai-agent-engineer** · `add-maf-agent`, `write-agent-prompt`: MAF package and
   `DependencyRuleTests`, resolver, `AgentStepRunner`, `PromptLibrary`, options, suggester,
   verifier. After 2 and 3.
5. **backend-dev** · `add-persistence`: configuration, repository, migration, normaliser adapter,
   options binding.
6. **backend-dev** · `add-use-case`: the eight handlers.
7. **backend-dev** · `add-api-endpoint`: endpoints, 503 mapping, `code` extension.
8. **frontend-dev** · `add-angular-feature`, `build-ui-component`, `add-signal-store`: panel,
   suggestions, dialog, store. Parallel with 4–7 (needs §3 and the UX spec).
9. **test-engineer** · `write-backend-tests`, `test-agents-with-fake-llm`,
   `write-frontend-tests`: §5 gaps.
10. **docs-sync** · `update-codebase-tour`, `update-adr-index`: tour (matcher, suggester,
    SkillAliases folders); `docs/architecture.md` (on-demand facade path, 503).
11. **devex-engineer** · `author-agent-workflow`: after ADR 0023 is accepted, update "the Api
    never calls agents" in `.claude/rules/architecture.md`.

## 7. Risks, decisions and open questions

Risks:
- Without step 8 merged, the live "Suggest" demo always says "not configured".
- Overlap is checked in code only; two tabs could race. Accepted for one user (ADR 0012).
- Edit-then-confirm is two calls; a failed confirm leaves the edit Suggested (AC7 wants it).
- Keyed DI fallback must not use `AnyKey`; a test pins this.

User decisions (2026-11-28):
1. Day 1 step 8 goes on a separate branch, merged before Day 2.
2. Rejected groups are stored (not re-suggested) but hidden in the UI.
3. Suggesting again keeps pending Suggested groups; only ungrouped skills are sent.
4. The skills panel shows group totals only.
5. A Confirmed group can be edited or deleted, not rejected.
6. ADR 0023 stays Proposed until gate 1.

Open questions: none beyond ADR 0023.

## 8. ADRs written

- [0023](../adr/0023-application-calls-on-demand-library-facades.md) (Proposed): synchronous
  facade calls, outcome enum, client resolver, `ErrorType.Unavailable` → 503. No new package
  evaluation.
