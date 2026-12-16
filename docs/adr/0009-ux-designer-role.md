# 0009. A UX designer agent designs screens before they are built

- **Status**: Superseded in part by [ADR 0041](0041-lean-agent-team-and-on-demand-skills.md) (the separate `ux-designer` agent is
  replaced by `architect`; a UX design before UI work is built still stands)
- **Date**: 2026-11-27

## Context

PlanForge's UI is shown in live demos and read by newcomers. Until now, `frontend-dev` decided
layout, states, keyboard behaviour and copy while it was coding, from the plan's API contract
only. That mixes two kinds of judgement in one step: what the user needs and how Angular builds
it. Gaps show up late, such as a missing empty state, a flow with no way back from an error, or a
field the screen needs but the contract lacks. The workspace team is described in
[ADR 0007](0007-claude-code-workspace.md); the user wants UX designed before frontend work starts
and checked before a feature is done, with Markdown deliverables and no HTML mocks.

## Decision

- We add a `ux-designer` subagent ([agent file](../../.claude/agents/architect.md), Opus). It
  writes only under `docs/ux/`: one spec per feature (`docs/ux/<feature>.md`) and the
  design-system spec (`docs/ux/design-system.md`). Specs use Markdown, ASCII wireframes and
  Mermaid flows.
- This extends [ADR 0007](0007-claude-code-workspace.md): the team gains a ninth agent and four
  skills (33 in total).
- It owns four skills: `design-user-flow` (user role, jobs, journey and screen map, checkpoints,
  error recovery; holds the spec template), `create-wireframe` (per-screen wireframe, smart page
  and presentational components, all states, keyboard and focus, responsive, copy, acceptance
  checklist), `define-design-system` (tokens and shared patterns named after the CSS custom
  properties in `src/web/src/styles.scss`) and `ux-review` (read-only heuristic and WCAG 2.2 AA
  review of built screens).
- In [feature-workflow](../../.claude/skills/feature-workflow/SKILL.md), features with UI get a
  UX step after the solution-architect's plan, because the screens must use the plan's
  contracts. The user approves plan and UX spec together at Gate 1. Backend-only work skips it.
- `frontend-dev` builds from the spec its brief links and stops if the spec conflicts with the
  contract. A UI fix with no spec follows `docs/ux/design-system.md` and reports any UX decision;
  a fix that changes a flow or layout goes to `ux-designer` first.
- At feature completion, `ux-review` runs in parallel with `code-reviewer`. Must-fix findings go
  to `frontend-dev` until the verdict is APPROVE; then `code-reviewer` re-checks the definition
  of done, which includes that approval. `ux-review` reads code only, so layout is judged from
  templates and SCSS.
- The UX designer specifies tokens and patterns; `frontend-dev` implements them.

## Alternatives considered

- **Leave UX to `frontend-dev`**: fewer steps, but design questions are answered implicitly in
  code and are not reviewed before the user approves the plan.
- **Make UX part of the solution-architect's plan**: one design step, but the plan grows large,
  and the architect's skills and model brief are about layers and contracts, not usability.
- **HTML or image mocks**: closer to the final look, but they cannot be diffed or reviewed in a
  pull request as easily, and they invite visual detail before structure is agreed.
- **Fold the UX review into `code-reviewer`**: one review, but it dilutes a checklist that is
  already long and separates the reviewer from the spec's author.

## Consequences

- Positive: screens, states and copy are agreed before code; accessibility is designed in and
  reviewed; contract gaps surface at Gate 1 instead of during the build.
- Negative: UI features take one more design step and one more review (Opus, once each).
  `ux-review` is read-only by instruction, not by tools, because the agent needs Write for specs.
- Enforcement: the feature-workflow gates, the `definition-of-done` item for UI features, and
  `frontend-dev`'s instruction to follow the linked spec and stop when it conflicts with the
  contract.
