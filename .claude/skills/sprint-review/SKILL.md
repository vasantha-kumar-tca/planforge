---
name: sprint-review
description: Scrum-master skill to report a finished or stopped backlog item - outcome per acceptance criterion, how to see it, verdict, checks, skipped findings, decisions, follow-ups. Honest and brief.
---

# Sprint review

Write for the user, who may not have followed every step. Lead with the outcome.

```
<Backlog item title>: <Done | Partly done | Blocked>

Acceptance criteria
1. ✅/❌ <criterion> — evidence (test name, endpoint, screen)

See it working
- <command or URL, sample input to use>

Quality
- Review: APPROVE / CHANGES REQUIRED (n must-fix open)
- UX review: APPROVE / CHANGES REQUIRED (UI work)
- Checks: backend build+tests, frontend lint+tests+build — pass/fail/not run
- Skipped review findings and why

Decisions
- ADR NNNN <title> (link)

Where to look
- [Key file](path) — one line each, 3–6 entries

Follow-ups
- ...

Proposed commit: <type>(<scope>): <summary>
```

Rules: never mark a criterion ✅ without evidence from a test, a check, or a subagent report
you verified. State anything unverified as unverified.
