# 0013. Free-text skills matched through user-confirmed alias groups

- **Status**: Accepted
- **Date**: 2026-11-27

## Context

Team members enter skills as free text (`C#`, `ASP.NET Core`, `dotnet`), and the Task Decomposer
names required skills in its own words (`.NET`). Exact string matching would report false gaps;
letting the LLM decide matches at runtime would make allocations non-deterministic and
unverifiable, which breaks golden rule 3 ("The LLM proposes; C# decides and verifies") and
[blueprint](../product/blueprint.md) FR-3 and NFR-5. The user wants to keep free text and confirm
synonyms once.

## Decision

- **Domain**: `SkillName` value object with a normalised key (trim, collapse spaces,
  case-insensitive invariant culture; symbols such as `#`, `+`, `.` are kept, so `C#` ≠ `C`).
  `SkillName` is the **only** place the normalisation rule is written.
  `SkillAliasGroup` aggregate: canonical name, a set of member skill names, and a status of
  *Suggested*, *Confirmed* or *Rejected*. Invariant: a normalised skill belongs to at most one
  confirmed group, so the groups are simple equivalence classes: membership is bidirectional
  (if `C#` ≈ `.NET`, a `.NET` task accepts a `C#` holder and a `C#` task accepts a `.NET`
  holder). v1 has no directional "implies" relation.
- **Suggestion (LLM)**: a Skill Alias Suggester agent receives skill names that are not in a
  confirmed group and returns proposed groups. They are stored as *Suggested*. Only the user can
  confirm, edit or reject them, on the Resource Pool screen and from the two hints below.
  Groups are pool-wide, so a confirmation anywhere applies to every project.
- **One normalisation rule, reached through a port.** The Domain cannot reference the agents
  library and the library cannot reference the Domain, yet the library must normalise skill
  names the LLM produces (blueprint choices, task skills). So:
  - Everything the host passes through ports (`IResourcePoolSource`, `ISkillAliasSource`)
    already carries keys made by `SkillName`.
  - For names the LLM produces, the library calls the `ISkillNameNormaliser` port
    (`string ToKey(string skillName)`, in Abstractions). The Infrastructure adapter
    `DomainSkillNameNormaliser` delegates to `SkillName`.
  - Inside the library a key is an opaque string compared ordinally; the library has no
    normalisation code of its own.
- **Matching (C#)**: a deterministic `SkillMatcher` tool in the agents library answers "does
  this member qualify for skill S at minimum proficiency P" and "how many members hold S". It
  matches the same key or the same confirmed group, using the member's highest proficiency in
  that group. Confirmed groups reach the library through `ISkillAliasSource`. Suggested
  and rejected groups are ignored.
- **Unknown task skills**: the Task Decomposer must choose required skills from the approved
  blueprint and the known skill vocabulary (a tool). A skill that matches nothing is a gap.
- **Alias hints**, computed by C# in the app's Application layer from *Suggested* groups (the
  library never sees those) and never applied without the user:
  - *Allocation Dashboard (Checkpoint 2)*: a task skill gap shows "would match N members if you
    confirm alias X". Tasks exist only after Checkpoint 1, so this is the first place a task
    skill can be checked.
  - *Tech Blueprint Review (Checkpoint 1)*: a choice with the *Potential Gap* badge shows the
    same hint for the choice's skill, so a false gap does not push the user to swap a choice.
    Confirming re-computes pool counts and tags before approval.

## Alternatives considered

- **Fixed skill taxonomy (pick from a list)**: deterministic, but the user explicitly chose free
  text, and any list goes stale.
- **LLM or embedding similarity at match time**: flexible, but results change between runs and
  cannot be unit-tested or explained.
- **Fuzzy string matching (edit distance)**: deterministic, but wrong for this domain: `Java`
  and `JavaScript` are close strings and different skills.
- **Normalisation in Abstractions, used by the Domain**: one copy, but the Domain may reference
  nothing ([architecture rules](../architecture.md)). **A copy in each side**: the two drift,
  and a drifted key silently breaks matches.
- **Directional "implies" relations** (`ASP.NET Core` implies `C#`): more precise, but needs
  graph rules and more UI; v1 uses equivalence groups.

## Consequences

- Positive: matching is reproducible and testable; the user controls which synonyms count; the
  LLM's knowledge of synonyms is still used, once, and reviewed.
- Negative: until aliases are confirmed, plans may show false gaps; equivalence is coarse
  (`C#` ≈ `.NET` is the user's call).
- Negative: one extra port (`ISkillNameNormaliser`) that every host must implement; a host
  without a Domain of its own can implement it in a few lines.
- Enforcement: unit tests for `SkillName` normalisation and the matcher; domain tests for the
  one-group invariant; a test that `DomainSkillNameNormaliser` and `SkillName` give the same
  key; review that no normalisation code (`ToLowerInvariant`, whitespace collapsing on skill
  names) appears in `src/Agents/**`; workflow re-validation rejects any assignment the matcher
  does not accept.
