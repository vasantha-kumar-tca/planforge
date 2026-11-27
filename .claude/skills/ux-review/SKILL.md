---
name: ux-review
description: UX-designer skill for the read-only review of built ReqMapper screens against their docs/ux spec - spec conformance, Nielsen's usability heuristics and WCAG 2.2 AA accessibility - reading templates and SCSS in src/web. Returns a verdict with prioritised findings for frontend-dev. Never edits files. Use at feature completion for any feature with UI, alongside code-reviewer.
context: fork
agent: ux-designer
---

# UX review

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Read-only: do not create or edit any file, including the spec. Spec changes are proposed in the
report.

## Gather

Read the feature's spec in `docs/ux/`, `docs/ux/design-system.md`, and every changed
`.html`, `.scss` and `.ts` file under `src/web/src/app/features/<feature>/` and
`src/web/src/app/shared/`, plus `src/web/src/styles.scss`. Use the file list in your brief.

You read code; you cannot render the screens. Judge layout at each width from the template
structure and the SCSS (grid, flex, media queries), and say so in the checklist result.

## Check, in this order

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

## Output

```
Verdict: APPROVE | CHANGES REQUIRED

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
