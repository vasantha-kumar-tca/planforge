# Plan: Years of experience in matching

Status: Draft for gate 1 (2026-12-10). Branch `feat/years-of-experience`.

## 1. Goal

A delivery manager records how many years each member has worked overall and in each skill.
When two members fit a task equally well on proficiency and specialisation, the allocator gives
the task to the one with fewer years, so senior people stay free for work only they can do.
Years are optional: a blank value means "not recorded" and existing members, plans and API
clients keep working.

Acceptance criteria (from the backlog item):

1. Total 8 and .NET 5 save and show.
2. Blank saves as not recorded; the list shows a dash.
3. .NET 9 with total 8 fails with a field error on the skill's years.
4. 51 or -1 gives a field error naming 0 to 50.
5. Skill years 2 vs 6: the 2-year member gets the task.
6. Equal skill years, totals 3 vs 10: the 3-year member gets it.
7. Recorded years rank before unrecorded.
8. Years never override the proficiency gap or specialisation.
9. Backward compatible for existing members and clients.

## 2. Design

- **ReqMapper.Domain** (`ResourcePool/`)
  - `YearsOfExperience`: value object, whole years from `Minimum = 0` to the policy maximum;
    `Create(int, ExperiencePolicy)` returns `Result<YearsOfExperience>`.
  - `ExperiencePolicy(int MaximumYears)`: record, throws if `MaximumYears < 1` (same shape as
    `WeeklyCapacityPolicy`).
  - `SkillEntry` gains `int? YearsOfExperience = null`.
  - `TeamMemberProfile.Create` gains `int? yearsOfExperience` and `ExperiencePolicy`; it checks
    the total, each skill's years, and "skill years ≤ total" (only when both values are valid),
    and still reports every broken rule at once.
  - `TeamMember.YearsOfExperience` and `MemberSkill.YearsOfExperience` (both nullable).
  - `ResourcePoolErrors`: `YearsOfExperienceOutOfRange(max)`, `SkillYearsAboveTotal(position,
    total)`; property constant `YearsOfExperience`.
- **ReqMapper.Application.Contracts**: no change.
- **ReqMapper.Application**
  - Requests, responses and the rules response gain the fields in §3.
  - `AddTeamMemberHandler`, `UpdateTeamMemberHandler` and `GetTeamMemberRulesHandler` inject
    `ExperiencePolicy`. `ResourcePoolMappings` maps years both ways.
  - `WhatIfContentEditor` AddMember copies the member's total and skill years (open question 5).
- **ReqMapper.Infrastructure**
  - `PlanningPolicyOptions.MaximumYearsOfExperience = 50`; validator requires 1 to 100.
    `AddPlanningPolicy` registers the `ExperiencePolicy` singleton.
  - `TeamMemberConfiguration`: optional owned `YearsOfExperience` on both the member and the
    skill, nullable `int` columns `TeamMembers.YearsOfExperience` and
    `TeamMemberSkills.YearsOfExperience`. Migration `AddYearsOfExperience` (nullable, no default,
    no data change).
  - `EfResourcePoolSource` copies years into `MemberAvailability` and `SkillLevel`.
  - `SampleTeam` gets the seed values in §8 (only seeds an empty pool).
- **ReqMapper.Api**: no new route. `appsettings.json` `PlanningPolicy:MaximumYearsOfExperience: 50`.
  Field errors use the existing ProblemDetails mapping.
- **ReqMapper.Agents.Abstractions**: `MemberAvailability` and `SkillLevel` gain an optional
  `int? YearsOfExperience = null` (positional, last, defaulted, so callers and JSON stay valid).
- **ReqMapper.Agents**
  - `SkillMatcher.HeldYears(PoolMemberSkills member, string skillKey)`: among the alias-group
    entries whose proficiency equals the held maximum, the largest known years; `null` if none.
    Taking the largest is deterministic and conservative (the member is not shown as more
    junior than any matching entry says).
  - `CapacityAllocator.InCandidateOrder`: two `ThenBy` steps after qualifications (ADR 0058).
    Unknown sorts after known by ordering on `(years is null, years)`.
  - `AllocationRequestValidator.ThrowIfMembersInvalid`: rejects negative total or skill years
    (`ArgumentException`). The library does not know the 50 cap; that is the host's policy.
  - `README.md`: the `IResourcePoolSource` row and contract notes mention the optional years.
- **src/web** (`features/resource-pool/`): models, form, skill rows, list and the shared
  `rm-skill-chip` per [resource-pool.md §9](../ux/resource-pool.md#9-years-of-experience-draft-gate-1-2026-12-10).

Patterns: value object + policy record (same as `WeeklyCapacity`/`WeeklyCapacityPolicy`);
the tie-break is two extra keys in the existing deterministic sort, no new strategy type.

## 3. Contracts

### Agents.Abstractions (public NuGet API, additive)

```csharp
public sealed record SkillLevel(string SkillKey, int Proficiency, int? YearsOfExperience = null);
public sealed record MemberAvailability(
    MemberId MemberId, IReadOnlyList<SkillLevel> Skills,
    decimal WeeklyCapacity, decimal LeaveHours, int? YearsOfExperience = null);
```

Plan versions and checkpoints that were saved before this change deserialise with `null` years
(unknown). Saved versions are not re-allocated.

### Domain

```csharp
public sealed record ExperiencePolicy(int MaximumYears);
public sealed record YearsOfExperience { public const int Minimum = 0; public int Value { get; }
    public static Result<YearsOfExperience> Create(int value, ExperiencePolicy policy); }
public sealed record SkillEntry(string Name, int Proficiency, int? YearsOfExperience = null);
public static Result<TeamMemberProfile> Create(string name, decimal weeklyCapacityHours,
    int? yearsOfExperience, IReadOnlyList<SkillEntry> skills,
    WeeklyCapacityPolicy capacityPolicy, ExperiencePolicy experiencePolicy);
```

Error messages (codes `ResourcePool.YearsOfExperienceOutOfRange`,
`ResourcePool.SkillYearsAboveTotal`):

| Target | Message |
|---|---|
| `YearsOfExperience` | Years of experience must be a whole number from 0 to {max}. |
| `Skills[i].YearsOfExperience` | same text (range) |
| `Skills[i].YearsOfExperience` | Years in this skill cannot be more than the member's total years of experience ({total}). |

### Application DTOs

| Record | Change |
|---|---|
| `AddTeamMemberRequest` | `+ int? YearsOfExperience = null` |
| `UpdateTeamMemberRequest` | `+ int? YearsOfExperience = null` (PUT replaces; see open question 1) |
| `SkillRequest` | `+ int? YearsOfExperience = null` |
| `TeamMemberResponse` | `+ int? YearsOfExperience` |
| `MemberSkillResponse` | `+ int? YearsOfExperience` |
| `TeamMemberRulesResponse` | `+ int MinimumYearsOfExperience, int MaximumYearsOfExperience` |

### Endpoints (unchanged routes)

- `POST /api/members`, `PUT /api/members/{memberId}`: 201/200 with `TeamMemberResponse`;
  400 ProblemDetails with `errors` keys `yearsOfExperience` and `skills[i].yearsOfExperience`
  for AC3 and AC4; a body without the fields is valid (AC9).
- `GET /api/members`, `GET /api/members/{memberId}`: responses include the years (null when not
  recorded).
- `GET /api/member-rules`: includes `minimumYearsOfExperience` (0) and
  `maximumYearsOfExperience` (50).

### Angular models

```ts
interface MemberSkill { name: string; proficiency: number; yearsOfExperience: number | null; }
interface TeamMember { id: string; name: string; weeklyCapacityHours: number;
  yearsOfExperience: number | null; skills: MemberSkill[]; }
interface SkillRequest { name: string; proficiency: number; yearsOfExperience: number | null; }
// AddTeamMemberRequest and UpdateTeamMemberRequest: + yearsOfExperience: number | null
// TeamMemberRules: + minimumYearsOfExperience: number; maximumYearsOfExperience: number
// SkillRowDraft: + years: string
```

The UI always sends the years fields (null when blank), so edits never clear them by accident.

## 4. Flow

Main (AC1, AC5):

1. The manager saves a member with total 8 and .NET 5. The form posts the request.
2. The handler builds `TeamMemberProfile.Create(..., 8, [.NET 4 yrs 5], capacity, experience)`;
   the repository stores both columns; the response shows 8 and 5.
3. Planning runs. `EfResourcePoolSource` returns `MemberAvailability` with years.
4. `CapacityAllocator` filters qualified members, sorts by gap, qualifications, skill years
   (`SkillMatcher.HeldYears`), total years, free hours, id, and assigns.

Failure (AC3): .NET 9 with total 8 → `ResultError` target `Skills[0].YearsOfExperience` →
400 with `errors["skills[0].yearsOfExperience"]` → the form shows the message under that row's
Years field and in the error summary; focus moves to the summary.

## 5. UX

Spec: [resource-pool.md §9](../ux/resource-pool.md#9-years-of-experience-draft-gate-1-2026-12-10);
chip change in [design-system.md, Skill chip](../ux/design-system.md). Summary:

- List: a right-aligned "Years" column after Hours per week (`yearsOfExperience`); null shows an
  em dash with hidden text "Not recorded". Narrow cards: "{n} years of experience" or
  "Experience not recorded".
- Skill chip: optional `years` input shows "· {n} yrs" (hidden ", {n} years").
- Form: "Total years of experience (optional)" `rm-number-field` (numeric, 2 chars, min/max from
  the rules) after Weekly capacity; a "Years (optional)" field per skill row. Non-integers get the
  shape-check message "Enter whole years, for example 5."; range and the total rule come from
  the API.
- States: no new loading/empty/error states; existing ones apply. No new tokens.
- Tab order: Name, capacity, total years, then per row Name, Proficiency, Years, Remove; Add skill;
  Cancel; Save. Targets ≥ 24 px; errors are text, never colour alone.

## 6. Tests

| Project | Behaviours | AC |
|---|---|---|
| Domain.Tests | `YearsOfExperience.Create`: 0, 50 ok; -1, 51 fail with range message. `TeamMemberProfileTests`: total and skill years stored; null allowed; skill > total fails at `Skills[i].YearsOfExperience`; equal allowed; skill years with blank total allowed; invalid total skips the cross check; all errors reported together. `ExperiencePolicy` rejects < 1. | 1-4 |
| Application.Tests | Add/Update handlers: years saved and returned; blank stays null; 400-style field errors for range and skill > total; request without years succeeds. Rules handler returns 0 and 50. What-If AddMember copies years. | 1-4, 9 |
| Infrastructure.Tests | Database round trip of null and values on both tables; `EfResourcePoolSource` maps years; `SampleTeam` profiles are valid under the policy; options validator rejects 0 and 101. | 1, 2, 9 |
| Api.IntegrationTests | POST with years → 201 and body; POST with 51 → 400 key `yearsOfExperience`; skill 9 / total 8 → key `skills[0].yearsOfExperience`; POST without the fields → 201 with nulls; `/member-rules` includes the bounds. | 1-4, 9 |
| Agents.Abstractions.Tests | Old JSON without years deserialises to null. | 9 |
| Agents.Tests (`Allocation/PlanAllocatorExperienceTests`, `SkillMatcherTests`) | 2 vs 6 skill years; equal skill years, totals 3 vs 10; known before unknown (skill and total); a smaller gap or fewer qualifications beat fewer years; shuffled member order gives the same result; `HeldYears` uses the max-proficiency alias entry and the largest years on ties, null when unknown; validator rejects negative years. | 5-8 |
| web (Vitest) | Form sends years and null for blank; non-integer shape error; API field errors land under total and row Years; list shows years and the dash with hidden text; card copy; chip years text. | 1-4 |

## 7. Work breakdown

One developer brief; each step ships its tests.

1. [developer · add-domain-model] `ExperiencePolicy`, `YearsOfExperience`, `SkillEntry`,
   `TeamMemberProfile`, entity properties, errors. Update `ProfileBuilder`/`MemberBuilder`
   ([developer · create-test-data-builders]) so the 66 existing call sites keep compiling.
2. [developer · add-persistence] Options value + validator, `ExperiencePolicy` registration,
   EF mapping, migration `AddYearsOfExperience`, `SampleTeam` seed values, appsettings.
3. [developer · add-use-case] DTOs, mappings, handlers, rules response, What-If copy.
   [developer · add-api-endpoint] integration tests only (no route change).
4. [developer · add-agent-tool] Contract fields, `SkillMatcher.HeldYears`, candidate order,
   validator, `EfResourcePoolSource` mapping, NuGet `README.md` contract note.
5. [developer · add-angular-feature] models and form/list wiring; [build-ui-component] chip
   `years` input, skill row Years field; [write-frontend-tests] specs. Parallel with 1-4 once §3
   is fixed.
6. [developer · update-codebase-tour] Only if a new file deserves a pointer (likely none);
   ADR index already updated.

## 8. Risks and open questions

Decided at gate 1 (2026-12-10):

1. PUT without years clears them (full-replace semantics).
2. Add a 10th sample member, Arjun Rao (40 h; Angular 3, TypeScript 3, RxJS 2, CSS 4, the same
   skills and levels as Sofia Rossi), so the demo has an exact tie on Angular, decided by years.
   The tie stays off .NET and Kafka, so "only Priya holds .NET" and "only Daniel holds Kafka"
   remain true.
3. The configured maximum is validated as 1 to 100.
4. Lowering the maximum below stored values: those members fail on their next save until the
   years are corrected; no clamping.
5. What-If "add member" copies the live member's years.

Proposed seed values (total; skill years):

| Member | Total | Skill years |
|---|---|---|
| Rahul Mehta | 12 | C# 10, ASP.NET Core 8, SQL Server 9, Angular 4, Azure 5 |
| Sofia Rossi | 9 | Angular 7, TypeScript 7, RxJS 5, CSS 9 |
| Arjun Rao | 4 | Angular 3, TypeScript 3, RxJS 2, CSS 4 |
| Daniel Okafor | 14 | Java 13, Spring Boot 9, PostgreSQL 10, Kafka 4 |
| Mei Lin | 7 | Python 7, PostgreSQL 4, Docker 3, ML 5 |
| Lukas Weber | 11 | Kubernetes 6, Docker 8, Terraform 5, Azure 7, GitHub Actions 4 |
| Aisha Khan | 6 | React 5, TypeScript 5, Node.js 6, MongoDB 3, Angular 1 |
| Tomás García | 8 | Test Automation 8, Playwright 3, Selenium 6, C# 4 |
| Priya Nair | 7 | .NET 6, C# 6, Azure 3, SQL Server 5, Power BI 2 |
| Emma Johansson | 10 | BA 10, Scrum 7, SQL 5, Power BI 3 |

Risks:

- Seeding runs only on an empty pool; existing demo databases need a reset or manual edits.
- Adding a defaulted positional parameter to public records is source compatible but changes
  the constructor signature (binary break for compiled consumers). Note it in the NuGet README
  and release notes; the package is pre-1.0.
- Years must not leak into prompts or findings (out of scope); review checks the prompt files
  are unchanged.

## 9. ADRs written

- [docs/adr/0058-years-of-experience-as-an-allocator-tie-break.md](../adr/0058-years-of-experience-as-an-allocator-tie-break.md) (Proposed, extends 0057)
