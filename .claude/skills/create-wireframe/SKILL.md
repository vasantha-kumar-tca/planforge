---
name: create-wireframe
description: UX-designer skill that specifies each screen of a feature in its docs/ux/<feature>.md spec - ASCII wireframe, layout regions, page (smart) and presentational components with their inputs and outputs, empty/loading/error/populated states, interactions, keyboard and focus order, responsive behaviour, UX copy, and an acceptance checklist frontend-dev and test-engineer can verify. Use after design-user-flow.
context: fork
agent: ux-designer
---

# Create a wireframe

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

## Steps

1. Read the feature's spec (`docs/ux/<feature>.md`, sections 1 to 4), the plan's contract,
   `docs/ux/design-system.md` and the components in `src/web/src/app/shared/`.
2. Add one block per screen to section 5 with the format below.
3. Fill section 6, the acceptance checklist, from all screen blocks.
4. If a screen needs a new token or shared pattern, list it and apply `define-design-system`.

## Screen block

````
### <Screen name> (`/route`, `pages/<name>-page/`, e.g. `resource-pool-page`)

```
+------------------------------------------------------------+
| Header: <title>                          [Primary action]  |
+----------------------+-------------------------------------+
| Region A             | Region B                            |
| ...                  | ...                                 |
+----------------------+-------------------------------------+
```

**Regions**: what each region is for, in reading order.

**Components**
| Component | Kind | Inputs (UX terms, DTO field) | Outputs (user intent) |
|---|---|---|---|
| `<name>-page` | page (smart) | store state | navigation |
| `<name>` | presentational, `features/<feature>/components/` or `shared/` | e.g. members (`MemberUtilisation[]`) | e.g. `memberSelected` (member ID) |

The example names are illustrations only; use the DTO names from the plan's §3.

**States**
| State | When | What is shown |
|---|---|---|
| Loading | request in flight | skeleton or progress with a text label |
| Empty | no data | message + the action that fixes it |
| Error | API ProblemDetails | message from section 4 + retry or way back |
| Populated | data present | the layout above |

**Interactions**: each user action → visible result → which output or store method.

**Keyboard and focus**: tab order; keys (Enter, Space, Escape, arrows); where focus goes after
save, delete, dialog close and errors; what is announced through a live region.

**Responsive**: layout at narrow (< 600 px), medium and wide widths; what stacks or collapses.

**Copy**: headings, labels, button text, empty-state and error messages, confirmations.
````

## Acceptance checklist (section 6)

Write each item so it can be checked by reading the templates and SCSS (`ux-review`) or by a
DOM-level test (test-engineer). Nobody renders the screen in a browser, so layout items are
judged from the templates and SCSS:

- [ ] `<screen>`: every state in its table renders with the specified copy.
- [ ] `<screen>`: the whole task can be done with the keyboard; focus order as specified.
- [ ] `<screen>`: status (gap, overload, error) is shown by text or icon as well as colour.
- [ ] `<screen>`: controls have labels; dynamic results are announced.
- [ ] `<screen>`: the template structure and SCSS (grid, media queries) implement the wireframe
      at each specified width. Judged by `ux-review` from the code.

## Rules

- Inputs name the DTO field they come from. If a value is not in the contract, it is a contract
  gap: report it, do not invent it.
- Presentational components never fetch data or decide business outcomes; they display what
  the page passes in and emit user intent.
- Prefer existing `shared/` components and design-system patterns.
- Wireframes show structure, not visual detail. Colours and sizes refer to tokens by name.
