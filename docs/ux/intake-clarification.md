# Intake clarification

- **Status**: Accepted (gate 1)
- **Plan**: [Intake clarification](../plans/intake-clarification.md) · **ADR**: [0053](../adr/0053-intake-scope-check-as-first-workflow-stage.md)
- **Builds on**: [Planning run](planning-run.md) (run panel, progress), [Redesign](redesign.md)
  §6.2 (frame tab notes), §6.3 (Documents tab), §14.1 (Blueprint tab views)

## 1. User and journey

The user is the person who uploads requirements and starts planning (the existing project owner
role; no new role). New path:

1. Documents tab → **Start planning**. The progress list shows a first step, "Checking the
   documents describe something to build".
2. The check finds no product or system to build. The run ends with status
   `NeedsClarification`. This is not an error.
3. The Documents tab shows the clarification panel: why, the questions, what to do next.
4. The user removes, replaces or adds a document, then presses **Start planning again**. A new
   run starts; the old run stays in history as it is.

If the check passes, the journey is the current one. If the check's answer is unusable,
planning continues and the existing warning list shows "The scope check was inconclusive;
planning continued."

## 2. Screen map

| Where | NeedsClarification shows |
|---|---|
| Project frame, Documents tab label | tab note "Needs input" (text; no colour-only signal; all reasons, §9) |
| Documents tab | clarification panel above the document list; action bar **Start planning again** |
| Blueprint tab run panel | short panel "Planning needs more detail" + link **Go to Documents** |
| Plan tab | unchanged empty state ("No plan yet") |
| `defaultTabFor` | Documents |

## 3. Wireframe: Documents tab, NeedsClarification

```
+--------------------------------------------------------------------------+
| Documents | Blueprint | Plan                       (Documents: Needs detail) |
+--------------------------------------------------------------------------+
| [panel, surface, hairline border, no icon]                               |
|  h3  Planning needs more detail                                          |
|  p   {clarification.summary}                                             |
|  p   Answer these in your documents:                                     |
|  ol  1. {clarification.questions[0]}                                     |
|      2. {clarification.questions[1]}                                     |
|      ... (2 to 5 items)                                                  |
|  p   Add or replace a document that describes the product or system to   |
|      build, then start planning again.                                   |
+--------------------------------------------------------------------------+
| Document list (unchanged: upload, status, remove)                        |
+--------------------------------------------------------------------------+
| action bar                                    [ Start planning again ]   |
+--------------------------------------------------------------------------+
```

Components:

- `rm-clarification-panel` (dumb, new): input `clarification: PlanningClarification`
  (required). No outputs. Renders `summary` and `questions` as text (interpolation only, never
  `innerHTML`).
- `DocumentsTabPage` (smart, existing): shows the panel when `planning.run()?.status ===
  'NeedsClarification'`; the action bar button calls the existing store start method.
- `rm-planning-run-panel` (dumb, existing): new `@case ('NeedsClarification')` with the h3, one
  sentence and a router link to the Documents tab.

## 4. States

| State | What shows |
|---|---|
| Loading (run not loaded) | existing tab skeleton; no panel |
| Running, stage `CheckingScope` | progress list, first step current: "Checking the documents describe something to build" |
| Populated (`NeedsClarification`) | the panel in §3 |
| Empty (no run) | unchanged; no panel |
| Error (start fails, e.g. 409) | existing page alert slot; the panel stays |
| No ready document | **Start planning again** disabled with the existing hint "Upload a document first" |

## 5. Keyboard, focus, announcements

- Order: tabs → panel (no interactive parts) → document list → **Start planning again**.
- When a live run turns into `NeedsClarification`, focus does not move. A polite live region
  (`role="status"`, the existing run-progress region) says "Planning stopped: the documents need
  more detail." Not `role="alert"`: it is not an error.
- The h3 is a real heading so screen-reader users can jump to it.
- Button and link targets keep the existing 44 px row height (above 24 px).

## 6. Copy

| Key | Text |
|---|---|
| Progress step | Checking the documents describe one product to build |
| Panel heading | Planning needs more detail |
| Questions lead | Answer these in your documents: |
| Next step | Add or replace a document that describes the product or system to build, then start planning again. |
| Action | Start planning again |
| Tab note | Needs input |
| Blueprint tab panel | The documents do not yet describe something to build. · Go to Documents |
| Live region | Planning stopped: the documents need more detail. |
| Warning `IntakeCheckInconclusive` | The scope check was inconclusive; planning continued. |

## 7. Visual and tokens

Reuses the panel surface, `--color-text` body text and the heading scale. No icon, no new token,
no new shared pattern: the heading text is the signal. Contrast is unchanged from the existing
panel (17.5:1 body text).

## 8. Acceptance checklist

- [ ] Every value shown comes from `PlanningRun.status`, `stage` or `clarification`.
- [ ] Questions render as an ordered list, as plain text.
- [ ] No `role="alert"`; announcement is polite.
- [ ] Tab note is text, not colour.
- [ ] Layout audit passes at 320 px and 1280 px (long questions wrap).
- [ ] Heading, lead, next step, run panel message and live region follow
      `clarification.reason` (§9); a long file name in the summary wraps at 320 px.

## 9. Reasons: different products and conflicting documents

Added by [Document consistency check](../plans/document-consistency-check.md) and
[ADR 0066](../adr/0066-intake-check-judges-one-product-and-cross-document-conflicts.md). Same
user, same journey and same layout as §1-§3; only the copy follows `clarification.reason`. The
summary and questions come from C# templates that name the files, so the panel still renders
`summary` and `questions` as plain text. The way out is the existing document list (**Remove**)
or uploading to another project, then **Start planning again**. No new component, route, token
or icon; the heading text is the signal.

| Copy key | `NotBuildable` (unchanged) | `DifferentProducts` | `ConflictingDocuments` |
|---|---|---|---|
| Panel heading (h3) | Planning needs more detail | The documents describe different products | The documents contradict each other |
| Questions lead | Answer these in your documents: | Decide before you plan again: | Settle these in your documents: |
| Next step | Add or replace a document that describes the product or system to build, then start planning again. | Keep only one product's documents in this project. Remove the others or upload them to a project of their own, then start planning again. | Correct or remove the document that is out of date, then start planning again. |
| Blueprint tab run panel (h3 + message) | Planning needs more detail · The documents do not yet describe something to build. | Planning stopped · The documents describe different products. | Planning stopped · The documents contradict each other. |
| Live region | Planning stopped: the documents need more detail. | Planning stopped: the documents describe different products. | Planning stopped: the documents contradict each other. |

Example (AC1), as C# writes it:

```
h3  The documents describe different products
p   These documents describe different products: a hiring platform in "TalentFlowAI.pdf";
    event planning in "Event Planning PRD.pdf". One run plans one product.
p   Decide before you plan again:
ol  1. Which product should this project plan?
    2. Can the documents for the other products move to a project of their own?
p   Keep only one product's documents in this project. ...
```

States, focus order and announcements politeness are as §4-§5. The copy table lives in one
constant map in `data-access/planning-messages.ts`, keyed by reason, so the panel, run panel and
announcement read the same words.
