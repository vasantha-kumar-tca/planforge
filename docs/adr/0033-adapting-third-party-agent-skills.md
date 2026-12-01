# 0033. Adapting third-party agent skills

- **Status**: Accepted
- **Date**: 2026-12-01
- **Extends**: [ADR 0007](0007-claude-code-workspace.md) (workspace, one owner per skill),
  [ADR 0009](0009-ux-designer-role.md) (ux-designer role) and
  [ADR 0022](0022-token-budget-workflow-for-the-agent-team.md) (context budget, part 4)

## Context

The `ux-designer` agent produced weak UI: misaligned rows, see-through sticky areas, card and
accordion stacks, weak hierarchy. Public Agent Skills already cover much of this. The evaluation
in [docs/plans/designer-skills-evaluation.md](../plans/designer-skills-evaluation.md) picked three
and the user approved adapting them:

- Anthropic `frontend-design` (Apache-2.0) becomes a new skill, `craft-visual-design`.
- Vercel `web-design-guidelines` (MIT; the underlying
  [Web Interface Guidelines](https://github.com/vercel-labs/web-interface-guidelines) repository
  is MIT too) becomes an on-demand `ux-review/reference/web-interface-rules.md`.
- Anthropic `design-critique` (Apache-2.0) is merged into the existing `ux-review` skill.

Plugin skills cannot be preloaded into a subagent, so the text has to be copied into
`.claude/skills/`. Copying third-party skill text raises questions this repository had not
answered: which licences are acceptable, how we know what we copied, how we credit it, whether
bundled scripts may come along, and how the copied text fits the context budget. Skill text is
also instructions to a model, so it is an attack surface in the same way code is.

## Decision

We adapt third-party skills under these rules, for this change and every later one:

1. **Licence.** Only permissive licences: MIT, Apache-2.0, BSD. A source with no clear licence is
   not copied; its ideas may be restated in our own words, with a credit line.
2. **Pinning.** Each adapted file records its source as `<repo URL>@<full commit SHA>` and the
   path inside the repo. We never track a branch. Updating means reading the upstream diff
   between the old and new SHA, re-applying our trims, and changing the SHA in the same commit.
3. **Attribution.** Each adapted file starts (after the frontmatter) with one line:
   `Adapted from <repo>@<sha> (<path>), <licence>. Changed by ReqMapper: trimmed and restated
   for an enterprise Angular tool.` Apache-2.0 §4(b) asks for this "prominent notice" on
   modified files. One file, `.claude/skills/THIRD_PARTY_NOTICES.md`, lists every source with
   its SHA and holds the full licence texts (Apache-2.0 once, each MIT copyright notice). It is
   not a skill folder, so it is never preloaded.
4. **Prompt-only, reviewed line by line.** We copy no scripts, binaries or data files. Before
   committing, the owner reads every copied line and removes tool calls, URLs to fetch, commands
   to run, connector or Figma sections, and framework advice that does not fit Angular.
5. **Budget.** Adapted content obeys ADR 0022: each SKILL.md ≤ 8 KB, an agent file plus its
   preloaded skills ≤ 20 KB, detail in on-demand `reference/` files. Adopting a skill must not
   grow an agent's preloaded total: new text is paid for by moving or cutting existing text.
6. **Ownership.** An adapted skill has one owner agent like any other skill; `devex-engineer`
   applies the change, and the owning agent reviews the wording.

## Alternatives considered

- **Install the plugins as they are.** No copying and no licence work, but plugin skills cannot
  be preloaded into subagents, they would follow upstream changes without review, and their
  marketing and Figma content does not fit this product.
- **Write our own skills from scratch.** No licence questions, but it throws away tested wording
  and hides where the ideas came from, which is worse for a showcase codebase.
- **Vendor whole skill folders unchanged.** Simple to update, but it breaks the budget, brings
  scripts the agent cannot run, and keeps advice we decided against (hero pages, React).

## Consequences

- Positive: the designer gets proven guidance at no budget growth; the origin and licence of
  every borrowed line is visible; the same rules apply to the next adapted skill.
- Negative: upstream improvements do not arrive by themselves; someone must diff and re-apply.
  The attribution line costs about 150 bytes per adapted SKILL.md.
- Enforcement: `.claude/hooks/tests/workspace-budget.test.mjs` checks the size budgets and that
  every SKILL.md or reference file containing `Adapted from` names a 40-character SHA and has an
  entry in `THIRD_PARTY_NOTICES.md`. The code-reviewer checks for scripts and fetch instructions.
