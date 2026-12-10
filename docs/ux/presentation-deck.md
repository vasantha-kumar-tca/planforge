# UX spec: Export the plan as a PowerPoint deck

- **Status**: Draft (Gate 1)
- **Plan**: Day 10, Presentation deck export; contract in
  [the plan's §3](../plans/day10-presentation-deck.md#3-contracts)
- **Module**: Executive Deck add-on ([blueprint](../product/blueprint.md), FR-17)

## 1. Users and jobs

- User role: delivery manager (from the backlog item).
- Job: "When I have a plan version I trust, I want to download it as an Executive or a Technical
  deck, so I can present it without rebuilding slides by hand."

## 2. Journey

```mermaid
flowchart LR
    Entry["Plan tab, version shown (current or older)"] --> M["Export deck menu"]
    M -- "Executive deck / Technical deck" --> B["Busy: Exporting deck…"]
    B -- "200, narrative Generated" --> T["Browser saves file; toast 'Deck downloaded'"]
    B -- "200, narrative Fallback" --> N["File saved; inline notice: standard wording used"]
    B -- "404 / 503 / network" --> E["Inline error in the page alert slot"]
    E --> M
    N --> M
    T --> M
```

The deck is of the version on screen. An older version opened read-only can be exported too:
exporting changes nothing in the plan.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Plan tab (existing) | `/projects/:projectId/plan` | `plan-tab-page` | Gains the "Export deck" menu button in the version row |

No new route, no new page.

## 4. Errors and recovery

| Situation (API status / case) | What the user sees | What they can do |
|---|---|---|
| 404 `Plans.VersionNotFound` (version deleted meanwhile) | Alert: "This plan version no longer exists. Reload the plan and try again." | Reload the page; export the version then shown |
| 400 `tone` (cannot happen from the menu) | Alert: "The deck could not be exported. Try again." | Pick a tone again |
| 503 `Plans.DeckExportNotAvailable` (add-on not installed) | Alert: "Deck export is not available on this server." | Nothing in the app; the menu stays so the message is discoverable |
| Network failure or 5xx | Alert: "The deck could not be exported. Check your connection and try again." | Pick a tone again |
| 200 with `ReqMapper-Deck-Narrative: Fallback` | File saved; inline notice (warning, not error): "Deck downloaded with standard wording: the AI summary was not available, so the narrative uses fixed text. All figures are from the plan." | Present as is, or export again later |

Errors never use a toast (design-system rule). The notice and alerts clear on the next export.

## 5. Screens

### Plan tab, version row (`/projects/:projectId/plan`, `pages/plan-tab-page/`)

```
+--------------------------------------------------------------------------------+
| Plan                                                     [Tree | Board]        |
| 12 tasks · 412 h estimated · 380 h assigned · ...   (rm-plan-summary)          |
| Version 3  Current   [history Versions] [msg Rebalance] [download Export deck v]|
|                                                         +--------------------+ |
|                                                         | Executive deck     | |
|                                                         | Technical deck     | |
|                                                         +--------------------+ |
+--------------------------------------------------------------------------------+
| (alert slot, role="alert")  Error: The deck could not be exported. ...         |
| (notice, inline alert, warning) Deck downloaded with standard wording: ...     |
+--------------------------------------------------------------------------------+
```

Busy (menu closed, trigger `aria-disabled="true"`):
`[Exporting deck…]` (the *Button* busy state). No plan yet (`view() === 'none'` or a run is building):
`No plan yet   [download Export deck v]` with the trigger `aria-disabled` and a visible muted
hint "Export is available once a plan exists." linked by `aria-describedby`.

**Regions**: summary heading; plan summary; version row (label, tag, Versions, Rebalance,
Export deck); the page's alert slot; the export notice under it.

**Components**

| Component | Kind | Inputs (UX terms, DTO field) | Outputs (user intent) |
|---|---|---|---|
| `plan-tab-page` | page (smart) | `deckExport` flow state; `plan.plan().versionId`, `projectId` | none new |
| `rm-overflow-menu`, labelled trigger | `shared/ui/overflow-menu/` | `label` "Export deck", `triggerText` "Export deck", `triggerIcon` `download`, `items` [{`executive`, "Executive deck"}, {`technical`, "Technical deck"}], `disabled` (no version), `busy`, `busyText` "Exporting deck…" | `selected` (tone id) |
| export notice | *Inline alert*, warning kind, rendered by the page (no shared component) | shown when `narrative` = `Fallback` | none; cleared on the next export or version change |

**States**

| State | When | What is shown |
|---|---|---|
| Unavailable | no `versionId` (no plan, building, or plan loading) | trigger `aria-disabled`, hint text |
| Idle | version shown | trigger enabled |
| Loading | request in flight | trigger "Exporting deck…" (Button busy state), `aria-disabled`; polite announcement "Exporting the executive deck." |
| Error | ProblemDetails or network | §4 message in the alert slot; trigger enabled |
| Populated (done) | 200 | browser saves `fileName`; toast "Deck downloaded: harbourview-library-v3-executive.pptx" (`fileName` from `Content-Disposition`); if `Fallback`, the notice instead of the toast |

There is no empty data state: the menu has two fixed items.

**Interactions**: choose a tone → busy → file saved → toast or notice (`deckExport.export(tone)`).
Selecting while busy is impossible (`aria-disabled`, clicks ignored).

**Keyboard and focus**: tab order: Versions → Rebalance (when shown) → Export deck. Enter,
Space or ArrowDown open the menu with focus on "Executive deck"; ArrowUp opens on the last item;
arrows, Home, End move; Enter or Space picks; Escape or Tab closes and returns focus to the
trigger. After picking, focus stays on the trigger (busy, still focusable). On error, focus stays
on the trigger and the alert is announced by `role="alert"`; the fallback notice is announced
by the page's `role="status"` region. Targets are the 32 px compact button.

**Responsive**: below 600 px the version row wraps; the trigger keeps its text (no icon-only
form); the menu opens below and flips above when short of room, aligned to the trigger's end.

**Copy**: trigger "Export deck"; items "Executive deck", "Technical deck"; busy "Exporting deck…";
hint "Export is available once a plan exists."; toast and alerts as in §4.

## 6. Acceptance checklist

- [ ] Plan tab: Unavailable, Idle, Loading, Error and Done states render with the copy above.
- [ ] Plan tab: export in both tones is possible with the keyboard alone; focus returns to the
      trigger after Escape, Tab, a pick and an error.
- [ ] Plan tab: busy is shown by text, not colour; the fallback notice has an icon
      and the word "standard wording".
- [ ] Plan tab: the trigger has a visible label and `aria-haspopup="menu"`, `aria-expanded`; busy
      and results are announced; disabled uses `aria-disabled` with a described reason.
- [ ] Plan tab: the version row wraps below 600 px without clipping the trigger or the menu.

## 7. Open questions

None for UX. The deck's slide design is in the plan §5 (slides are not a web screen). The
redesign is in [deck-redesign.md](../plans/deck-redesign.md) with a
[preview of the key slides](visual-directions/deck-redesign.html).
