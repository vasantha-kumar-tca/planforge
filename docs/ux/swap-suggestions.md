# UX spec: Swap suggestions

- **Status**: Approved (Gate 1)
- **Plan**: backlog item 4, swap suggestions; contract in
  [swap-suggestions.md §3](../plans/swap-suggestions.md#3-contracts); decision
  [ADR 0054](../adr/0054-swap-suggestions-from-an-on-demand-agent-with-a-client-held-conversation.md)
- **Module**: Guided Planning Wizard, checkpoint 1 (tech blueprint review). Extends the Swap dialog
  of [planning-run.md §5.4](planning-run.md); chat precedent [what-if-chat.md](what-if-chat.md).

Every value shown comes from `SwapSuggestionsResponse`. The UI counts nothing: the people count is
`poolHolderCount`, the turns left are `remainingTurns`.

## 1. Users and jobs

- User role: delivery manager / architect reviewing the blueprint (planning-run.md §1).
- "When I want to swap a technology but am not sure what to pick, I want to ask for a few
  alternatives in plain words and see how many people already hold each skill, so I can pick one
  the team can staff."

## 2. Journey

```mermaid
flowchart LR
    R["Blueprint tab, review"] -- "Swap {layer}" --> D["Swap dialog"]
    D -- "Get suggestions (optional text)" --> S{{"Suggestions 2-3 or none"}}
    S -- follow-up message --> S
    S -- "Use this" --> F["Technology and Skill name filled in"]
    D -- type manually --> F
    F -- "Save swap" --> M{{"Mandated? confirm"}}
    M --> R2["Review shows pending swap"]
    D -- Cancel / Escape --> R
```

Checkpoint 1 is unchanged: a suggestion only fills the fields; Save swap and Approve blueprint
decide. Closing the dialog discards the conversation.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Swap dialog | none (dialog on the Blueprint tab) | `blueprint-tab-page` + `swap-flow` + `swap-choice-dialog` | Fields, suggestion chat, Save |

## 4. Errors and recovery

Errors show as a reply in the conversation; the Technology and Skill name fields and Save swap
keep working in every case (AC6).

| Situation (status / code) | What the user sees | What they can do |
|---|---|---|
| 400 `SwapSuggestions.MessageTooLong` | Field error under the message: the ProblemDetails `errors.message` text ("A message can have at most {n} characters.") | Shorten, send |
| 400 `SwapSuggestions.TooManyTurns` | Limit note (copy below); composer disabled | Pick, type, or close and reopen |
| 400 `SwapSuggestions.EarlierTurnInvalid` / other 400 | "The conversation could not be sent. Close and reopen the dialog to start again." | Close, reopen |
| 409 `Planning.RunNotAwaitingReview` / `Planning.NoBlueprintYet` | "This blueprint is no longer waiting for review." | Cancel |
| 503 `SwapSuggestions.LlmNotConfigured` | "The AI model is not set up, so suggestions are not available. You can still type a technology above." | Type manually |
| 503 `SwapSuggestions.LlmUnavailable` (incl. timeout) | "The AI model did not answer. Try again." + **Try again** | Retry (resends the same message) |
| 503 `SwapSuggestions.InvalidModelResponse` | "The AI model gave an answer that could not be used. Try again or rephrase." + **Try again** | Retry or rephrase |
| 404 run or project | "This planning run no longer exists." | Cancel |
| Network error | "Could not reach the server. Try again." + **Try again** | Retry |

## 5. Screens

### 5.1 Swap dialog with suggestions (`swap-choice-dialog`, Dialog size `md`)

```
+------------------------------------------------------------------+
| Swap Backend technology                                          |
|------------------------------------------------------------------|
| Current choice: Java (Mandated).                                 |
| Technology  [Go_______________________]  1 to 100 characters     |
| Skill name  [Go_______________________]  1 to 100 characters     |
|                                                                  |
| Ask for suggestions                                   (h3)       |
| Your messages, the blueprint and the pool's skill names are sent |
| to the AI model. Nothing is saved until you save the swap.       |
| (conversation list)                                              |
|  You: something lighter than Java                                |
|  ReqMapper: 3 suggestions                                        |
|   +------------------------------------------------------------+ |
|   | Go                                          [Use this]     | |
|   | Skill: [Go]   (users) 2 people in the pool hold this skill  | |
|   | Small runtime and fast start-up for the API services.       | |
|   +------------------------------------------------------------+ |
|   | Kotlin                                      [Use this]     | |
|   | Skill: [Kotlin] (warning) 0 people in the pool hold this skill | |
|   | ...                                                         | |
|   +------------------------------------------------------------+ |
|  You: which one runs on the JVM?                                 |
|  ReqMapper: 2 suggestions ...                                    |
| Describe what you want (optional)                                |
| [__________________________________________]  [Get suggestions]  |
| 4 more messages in this conversation.                            |
|------------------------------------------------------------------|
|                                   [Cancel]  [Save swap]          |
+------------------------------------------------------------------+
```

**Regions** (reading order): intro; the swap fields (unchanged, in `<form id="swap-choice-form">`);
the suggestions section (`<section aria-labelledby>` with an `h3`), holding the privacy note, the
conversation (`<ol aria-label="Suggestion conversation">`, newest last) and the composer, which is
its own `<form>`, a sibling of the swap form, never nested; the footer (outside the scroll area).

**Suggestion card** (one per `suggestions[]` item, in API order): `technology` as the card title;
"Skill:" + skill chip with `skillName`; holders line from `poolHolderCount`: icon `users` +
"{n} people in the pool hold this skill" ("1 person … holds"), and for 0 icon `warning` + "0 people
in the pool hold this skill" (text, not colour, carries the meaning); `reason` as plain text;
button **Use this** (secondary, compact, `aria-label="Use this: {technology}"`, so the visible label stays in the accessible name). Cards of earlier
replies stay usable. The card last used shows "In use" text next to its button
(`aria-pressed="true"`) until the fields change.

**Components**

| Component | Kind | Inputs (DTO field) | Outputs |
|---|---|---|---|
| `blueprint-tab-page` | page (smart) | `SwapSuggestionsStore` (provided by the page) | `start(runId, layer)` on open, `ask`, `retry`, `reset` on close |
| `swap-flow` | presentational | `chat` (`SwapChatView`) passed through | `suggestionsAsked(message)`, `suggestionsRetried` |
| `swap-choice-dialog` | presentational | `chat` (`SwapChatView`) | `suggestionsAsked`, `suggestionsRetried`; picking fills its own fields, no output |
| `swap-suggestion-chat` (new, `features/projects/components/`) | presentational | `chat`: `entries`, `asking`, `remainingTurns`, `messageError`, `pickedTechnology` | `asked(message)`, `retried`, `picked(SwapSuggestion)` |
| `SwapSuggestionsStore` | store | `PlanningApiService.suggestSwaps` | entries, asking, remainingTurns, messageError |

**States**

| State | When | What is shown |
|---|---|---|
| Empty | dialog opened | "No suggestions yet. Describe what you want, or leave it empty for general alternatives." |
| Asking | request in flight | Button busy "Asking…"; row "Finding alternatives…" in the list; message field read-only; fields and Save still usable |
| Populated | reply with suggestions | cards as above |
| No valid suggestions | 200 with `suggestions: []` (AC4) | Reply "No usable suggestions this time. Try other words, or type a technology above." |
| Error | §4 | Reply with the §4 copy and its button (Try again only on the newest error) |
| Limit reached | `remainingTurns = 0` or 400 `TooManyTurns` | Composer disabled; note "This conversation has reached its message limit. Pick a suggestion, type your own, or close and reopen the dialog to start again." |

**Interactions**: Get suggestions (button, or Enter in the message field) → `asked(message)` →
store sends message + earlier successful turns. Use this → the dialog sets Technology and Skill
name to the card's values (replacing what was typed) and the status region announces. Try again →
`retried` → the store resends the failed request. Save swap → unchanged (Mandated confirm, then
the pending swap); nothing is sent before it (AC3). Cancel/Escape → dialog closes, store `reset()`.
Escape is not blocked while asking; the in-flight request is cancelled.

**Keyboard and focus**: on open, focus goes to Technology (unchanged). Tab order: Technology,
Skill name, Use this buttons (oldest card first), Try again, message field, Get suggestions,
Cancel, Save swap. Enter in the message field sends the chat form only; Enter in Technology or
Skill name still saves the swap. The message field is read-only while a request runs. After a
reply, focus stays in the message field; after Try again, focus moves to the message field. At the
turn limit the composer stays visible but disabled, and focus moves to the limit note. After Use this,
focus stays on that button. A visually hidden `role="status"` region (polite) announces "{n}
suggestions ready.", "No usable suggestions this time.", the error copy, and after Use this
"{technology} and {skillName} are filled in. Save swap to use them." Card contents are not
announced in full. All buttons are at least 24 px; nothing is hover-only.

**Responsive**: at 600 px and wider, Dialog `md`; the card title row is title left, Use this right.
Below 600 px (down to 320 px) the dialog is full screen, the card stacks (title, skill, holders,
reason, Use this full width at 44 px), the composer stacks (field above, button full width), chips
and long names wrap, never truncate. No horizontal scroll at 320 px.

**Copy**: section heading "Ask for suggestions"; message label "Describe what you want
(optional)", hint "For example: something lighter than Java"; button "Get suggestions", busy
"Asking…"; user row "You: {message}" or "You asked for alternatives." when empty; reply heading
"{n} suggestions" / "1 suggestion"; turns note "{remainingTurns} more messages in this
conversation." (shown after the first reply; "1 more message" singular).

## 6. Acceptance checklist

- [ ] Swap dialog: every state in 5.1 renders with its copy; every §4 error shows its action.
- [ ] Each card shows technology, skill, reason and the holders line from `poolHolderCount`; 0
      shows the warning icon and text and stays selectable.
- [ ] Use this fills both fields and emits nothing; only Save swap emits `saved`.
- [ ] The composer is a separate form: Enter in it never saves the swap.
- [ ] Keyboard order and focus as 5.1; the status region announces replies, errors and fills.
- [ ] Limit reached disables the composer with the note; fields and Save keep working.
- [ ] At 320 px the dialog is full screen, cards and composer stack, no horizontal scroll.

## 7. Decisions (gate 1)

1. The chat sees the proposed blueprint only; pending swaps on other layers are ignored.
2. Mandated technologies are the blueprint Mandated choices only (no digest mandates).
3. Limits: 6 messages per conversation, 500 characters per message.
4. The conversation is discarded when the dialog closes.

Design-system changes: none. Reuses Dialog, Button (compact), Form field, Skill chip, icons
`users` and `warning`; if `users` is not in the icon set, the developer adds it (Lucide) and logs it
in the design-system change log.
