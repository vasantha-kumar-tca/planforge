# 0044. What-If changes: parsed by a facade, resolved, checked and applied in C# from a stateless change set

- **Status**: Accepted
- **Date**: 2026-12-07
- **Extends**: [ADR 0023](0023-application-calls-on-demand-library-facades.md),
  [ADR 0043](0043-linear-plan-version-history-with-restore-as-a-frozen-copy.md) (not superseded).
- **Departs from**: the [agentic architecture plan](../plans/agentic-architecture.md) rows for the
  What-If Parser (§3.2 `ChangeSetProposal` "keyed by `MemberId`", §5 "roster (IDs, names)") and its
  open question 14 (automatic, streamed refresh after a What-If change). Plans are not ADRs, so
  nothing is superseded; this ADR records the change.

## Context

FR-14 lets a delivery manager type "Rahul is on leave for two weeks" and see it as structured
changes before anything is saved. The user decided: six change kinds (leave, weekly capacity,
add person, remove person, pin, unpin), several per message; leave in weeks is converted by C#
at the person's weekly capacity; "add person" adds an existing pool member or a placeholder to
this plan only, never to the Resource Pool; preview first, then apply all or nothing as a new
plan version; only the latest version can be changed; the chat log is not stored, but each
version stores the change set that made it; two people with the same name must trigger a
question; explanations stay on demand (ADR 0039, 0042).

Forces: a model must never decide who is meant when two names match, never do arithmetic and
never assign work (golden rule 3). Its output and the user's message are untrusted. A preview
must not be applied against a plan that changed after it was made. The agents library must stay
free of app types.

## Decision

- **`IWhatIfParser` is an on-demand facade** in Abstractions `WhatIf/`, like
  `ISkillAliasSuggester`: `ParseAsync(WhatIfParseRequest, CancellationToken)` returns
  `WhatIfParse` with a `WhatIfParseOutcome` (`Completed`, `LlmNotConfigured`, `LlmUnavailable`,
  `InvalidModelResponse`). The request holds the message, the people's display names and the
  tasks (ID and title); no member IDs, no hours. The parser has no tools.
- **The parser copies names as written; C# resolves them.** The model returns `personName`
  exactly as the user wrote it. Application matches it against the plan's people and the pool
  (full name, then first name, case-insensitive). One match resolves; two or more become a
  question listing every match; none is "unknown person". The ambiguity rule is therefore
  deterministic and tested, not a model judgement.
- **All or nothing on bad model output.** The library verifier rejects the whole answer
  (`InvalidModelResponse`, after the usual one repair attempt) when any change has an unknown
  kind, a missing or extra field for its kind, a number out of range, text over its length cap,
  or there are more than `MaxWhatIfChanges` changes. A partly valid answer is never shown.
- **The preview is stateless.** The preview response carries each change as a resolved
  `WhatIfChangeRequest` (member ID, task ID, weeks or hours, placeholder details) and the ID of
  the version it was checked against. Choosing a person or applying sends those requests back;
  the server never stores a preview. Apply refuses (409 `WhatIf.PreviewStale`) unless that
  version is still the latest, and re-runs every check, so a forged or outdated request cannot
  slip through. Apply never calls the model.
- **C# checks and computes everything** in `Helpers/WhatIf/`: leave hours (weeks × the person's
  weekly capacity in the base version), capacity bounds (`WeeklyCapacity.Create`), conflicts,
  placeholders' skill keys and proficiency, and pins. Pins are checked by one dry-run of
  `IPlanAllocator` with the changed pool: a pinned task left unassigned with
  `PinnedMemberNotQualified` or `PinnedMemberOverCapacity` rejects that change with
  `MemberNotQualified` or `ExceedsAvailableHours`, the same words as rejected suggestions.
- **Plan-local people live in the version's content.** The pool in
  [PlanContent](../../src/App/ReqMapper.Application.Contracts/Models/Plans/PlanContent.cs) is
  already a frozen per-version copy, so leave, capacity, add and remove edit that copy.
  Placeholders are ordinary `MemberAvailability` rows with a new `MemberId`, plus a new init
  property `PlanContent.Placeholders` (member ID and label) for their names. The content is
  `jsonb`, so this needs no migration.
- **The change set is stored on the version** in a new nullable `jsonb` column `WhatIfChanges`
  (`IReadOnlyList<WhatIfChange>`, Domain), with `PlanVersion.CreateNextWithWhatIf` and the new
  origin `WhatIf`. The message itself is not stored.
- **No automatic refresh.** After apply, the new version shows its C# numbers and computed
  findings; explanations and the risk review are asked for on demand, as for every version.

## Alternatives considered

- **Send member IDs and let the model pick the person** (the agentic plan's design): fewer steps,
  but with two Rahuls the model would silently choose one, and AC4 would depend on the model.
- **Store the preview server-side and apply it by ID**: shorter apply request and no re-check,
  but it adds a table, an expiry rule and clean-up for a value the client already holds; the
  re-check is cheap and also covers a pool that changed since.
- **Add placeholders to the Resource Pool with a flag**: reuses member code, but breaks the user
  decision that the pool never changes, and leaks plan-local people into other projects.
- **Keep the per-change accept/reject of suggestions**: rejected by the user; one message is one
  all-or-nothing change set, and the user rephrases instead.

## Consequences

- Positive: the demo works with deterministic, unit-tested numbers; a hostile message can at
  worst produce a preview the user reads and discards; no preview table; one migration.
- Positive: compare and restore (7a) work unchanged, because placeholders and overrides are part
  of the frozen content.
- Negative: the apply request is larger and repeats the checks; names are matched literally, so
  a misspelt name is "unknown person" and the user retypes it.
- Negative: placeholder names are only in the version content, so the version list shows a
  change's label from the stored change set, not from the content.
- Enforcement: Application tests for resolution, conversion, conflicts and every rejection;
  library verifier tests with hostile output; Api tests for 409 stale and non-current versions;
  architecture tests keep `WhatIf/` free of App references; review.
