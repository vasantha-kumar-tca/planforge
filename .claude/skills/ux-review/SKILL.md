---
name: ux-review
description: UX-designer read-only review of built screens against their docs/ux spec, Nielsen heuristics and WCAG 2.2 AA. Returns a verdict with prioritised findings. Use at feature completion for UI work.
context: fork
agent: ux-designer
---

Adapted from https://github.com/anthropics/knowledge-work-plugins@0f9465302d18cc503f46846404d270678dc2e971 (design/skills/design-critique/SKILL.md), Apache-2.0. Changed by ReqMapper: trimmed and restated for an enterprise Angular tool.

# UX review

## Task

$ARGUMENTS

Read-only: edit no file, including the spec; propose spec changes in the report.

## Gather

Read the feature's spec in `docs/ux/`, `docs/ux/design-system.md`, and every changed
`.html`, `.scss` and `.ts` file under `src/web/src/app/features/<feature>/` and
`src/web/src/app/shared/`, plus `src/web/src/styles.scss`. Use the file list in your brief.

You read code; you cannot render built screens. Judge layout per width from templates and SCSS
(grid, flex, media queries) and say so. The test-engineer runs the browser layout audit
(`audit-app.mjs`, checks C1-C12, ADR 0036); use its report from your brief and treat a failed check as a finding.

## Check, in this order

0. **First impression (5 seconds)**: what the eye sees first, whether that is right, whether the
   screen's purpose is clear.
1. **Spec conformance**: every screen, region, component split, state, interaction, focus rule
   and copy string in the spec is present. Every item in the spec's acceptance checklist passes.
2. **Accessibility (WCAG 2.2 AA)**: semantic elements, labelled controls, keyboard access and
   focus order, visible focus, focus not obscured, target size, live regions for streamed or
   async results, colour never the only signal, tokens with sufficient contrast, reduced motion.
3. **Heuristics (Nielsen)**: visibility of system status, match with the domain's words, user
   control and freedom (cancel, undo, back), consistency with the design system, error
   prevention, recognition over recall, efficiency for repeat use, minimal design, helpful
   error messages with a way forward, help where a step is unclear.
4. **Boundaries**: no business calculation in templates or components; values shown come from
   the API; no hard-coded colours or sizes outside tokens.
5. **Hierarchy and consistency**: reading order, emphasis, tokens, like elements behaving alike.
   Label each finding Critical, Moderate or Minor (must fix, should fix, nice to have).

HTML, CSS and form rules: `.claude/skills/ux-review/reference/web-interface-rules.md`.

## Output

```
Outcome: APPROVE|CHANGES - <one line>
Files: <files reviewed>
Checks: <results>
Open issues: <none, or the findings below>

Must fix (blocks approval)
1. path/file.component.html:42 — problem — user impact — suggested fix — owner agent

Should fix
...

Nice to have
...

Spec checklist: <each item pass/fail>
Spec changes proposed: <none | list for the ux-designer to apply after the review>
```

Must fix: an accessibility failure, a missing state, a broken keyboard path, or a deviation
from the spec that changes behaviour. APPROVE only with zero must-fix findings and a passing
spec checklist. Every finding cites a file and line. Do not report what lint or the
formatter already enforce.
