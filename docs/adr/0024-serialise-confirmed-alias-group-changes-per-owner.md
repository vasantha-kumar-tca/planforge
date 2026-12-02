# 0024. Changes to confirmed alias groups are serialised per owner

- **Status**: Accepted
- **Date**: 2026-11-28
- **Extends**: [ADR 0013](0013-confirmed-skill-aliases-for-matching.md) (not superseded),
  [ADR 0019](0019-postgresql-on-localhost-for-the-app-database.md)

## Context

[ADR 0013](0013-confirmed-skill-aliases-for-matching.md) makes confirmed alias groups simple
equivalence classes: a normalised skill belongs to at most one confirmed group. The library
depends on this. [`SkillHolderCounter`](../../src/Agents/ReqMapper.Agents/Matching/SkillHolderCounter.cs)
builds a [`SkillMatcher`](../../src/Agents/ReqMapper.Agents/Matching/SkillMatcher.cs), which throws
if a skill key is in two confirmed groups, so an overlap would break the Resource Pool counts and
planning.

The Domain checks the rule in
[`ConfirmedAliasGroups.EnsureNoOverlap`](../../src/App/ReqMapper.Domain/SkillAliases/ConfirmedAliasGroups.cs)
before a group is confirmed, created as confirmed, or edited. That check reads the owner's groups
and then the use case saves. Two requests running at the same time could each pass the check and
together save two overlapping groups. A database constraint cannot stop this: the rule spans rows
of different groups (and their alias rows), which a unique index or check constraint cannot express.

## Decision

We serialise every change to one owner's confirmed groups with a PostgreSQL transaction-scoped
advisory lock.

- The three use cases that can change confirmed groups (Confirm, CreateConfirmed and Update) call
  the port `ISkillAliasGroupRepository.BeginConfirmedGroupsChangeAsync`, which returns an
  [`IConfirmedGroupsChange`](../../src/App/ReqMapper.Application.Contracts/Repositories/SkillAliases/IConfirmedGroupsChange.cs).
  While it is held, they load the groups, run the overlap check and make the change.
  `CommitAsync` saves and commits; disposing it without a commit rolls back.
- The adapter
  [`ConfirmedGroupsChange`](../../src/App/ReqMapper.Infrastructure/Persistence/Repositories/ConfirmedGroupsChange.cs)
  starts a transaction and runs
  `pg_advisory_xact_lock(hashtextextended('skill-alias-groups:<owner>', 0))`. A second change for
  the same owner waits until the first commits or rolls back. PostgreSQL releases the lock when
  the transaction ends, so a crashed request never leaves it held.

## Alternatives considered

- **Serializable isolation**: PostgreSQL detects the conflicting reads and aborts one
  transaction. Correct, but every caller must catch serialization failures and retry the whole
  use case, which adds a retry loop to three handlers for a rare race and is harder for a
  newcomer to follow than "wait for the lock".
- **Constraint triggers**: a deferred trigger could re-check overlap at commit. It moves a
  domain rule into SQL, duplicates `SkillName` key logic in the database, and still needs care
  with concurrent commits.
- **Make the counter tolerate overlap**: `SkillMatcher` could merge or ignore overlapping groups.
  That hides broken data, makes matching depend on which group wins, and weakens the invariant
  ADR 0013 relies on.

## Consequences

- Positive: the "check, then save" sequence is safe without retries; the rule stays in the
  Domain; the lock is PostgreSQL-specific but lives only in Infrastructure, and Application sees
  only the port.
- Negative: the key is a hash, so two owners can share one; a collision only makes them wait
  for each other and never makes the check wrong. Changes for one owner run one at a time, which
  is fine for single-user v1 ([ADR 0012](0012-single-user-v1-with-ownership-seam.md)).
- Negative: no retrying EF Core execution strategy may be configured on these transactions.
  Retrying strategies reject user-started transactions, and a retry after the lock is released
  would save without the check that guarded it.
- Enforcement: Infrastructure tests against PostgreSQL for the lock and rollback-on-dispose;
  Application tests that the three handlers check overlap inside the change; code review that
  any new use case changing confirmed groups goes through `BeginConfirmedGroupsChangeAsync`.
