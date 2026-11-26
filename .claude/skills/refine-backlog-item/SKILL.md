---
name: refine-backlog-item
description: Scrum-master skill to turn a user request or a roadmap day into a clear ReqMapper backlog item - user story, scope and out-of-scope, acceptance criteria in Given/When/Then, demo moment, and open questions for the user - before any design or build work starts.
---

# Refine a backlog item

Produce this, then confirm it with the user (AskUserQuestion for real decisions only):

```
Backlog item: <short title>
Story: As a <delivery manager | architect | team lead>, I want <capability> so that <outcome>.
Roadmap link: docs/product/blueprint.md → <day/module>

In scope:
- ...
Out of scope (explicitly):
- ...

Acceptance criteria:
1. Given <state>, when <action>, then <observable result>.
2. ...
(Include at least one failure/edge case, e.g. an engineer at full capacity, an empty pool,
an unknown skill.)

Demo moment: what the user will see in the UI or API to know it works.

Open questions for the user:
- ...
```

Rules:

- Criteria must be observable and testable; no implementation details ("uses EF Core") unless
  the user mandated them.
- Split anything larger than about one roadmap day into several items, each demoable.
- Check `docs/adr/` so criteria do not contradict accepted decisions.
- Do not design the solution; that is the solution-architect's job.
