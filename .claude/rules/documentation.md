---
paths:
  - "docs/**"
  - "**/*.md"
---

# Documentation standard

Docs exist so a newcomer can explore and demo the codebase without the original author.

- **`docs/architecture.md`**: layers, the agents library boundary, the agent workflow, and the
  request flow. Mermaid diagrams. Update it when the structure changes.
- **`docs/codebase-tour.md`**: "start here" reading order with links to real files
  (`[PlanningWorkflow](../src/Agents/ReqMapper.Agents/Workflow/PlanningWorkflow.cs)`).
  Update it when a feature adds a place a newcomer should look.
- **`docs/adr/NNNN-title.md`**: one Architecture Decision Record per significant decision,
  using `docs/adr/0000-template.md`. ADRs are never edited after acceptance except to mark
  them superseded by a newer ADR.
- **Project READMEs** under `src/Agents/*` are NuGet package readmes: what it is, how to
  register it, what the host must provide.

Style: short sentences, present tense, concrete examples, links to code instead of copies of
code. Every relative link must resolve.
