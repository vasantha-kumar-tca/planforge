# UX spec: Blueprint discussion

- **Status**: Proposed (Gate 1)
- **Plan**: backlog item 11, [blueprint-discussion.md](../plans/blueprint-discussion.md) (contract §3);
  decision [ADR 0055](../adr/0055-blueprint-discussion-through-an-advisor-agent-whose-changes-become-swaps.md)
- **Module**: Guided Planning Wizard, checkpoint 1 (tech blueprint review). Sits next to the Swap
  flow of [planning-run.md §5.4](planning-run.md) and reuses the chat patterns of
  [swap-suggestions.md](swap-suggestions.md) and [what-if-chat.md](what-if-chat.md).

Every value shown comes from `BlueprintDiscussionResponse` or the blueprint already loaded. The UI
counts and derives nothing: holders are `poolHolderCount`, the tag is `originIfAccepted`, the gap is
`potentialGap`, turns left are `remainingTurns`.

## 1. Users and jobs

- User role: delivery manager / architect reviewing the blueprint (planning-run.md §1). No new role.
- "When a choice looks wrong or unclear, I want to ask why and push back in plain words, and get
  revised choices I can accept, so I approve a blueprint I agree with."

## 2. Journey

```mermaid
flowchart LR
    R["Blueprint tab, review"] -- "Give feedback" --> D["Discussion dialog"]
    D -- "Send message" --> A{{"Answer + 0-3 proposed changes"}}
    A -- follow-up --> A
    A -- "Accept" --> P["Change becomes a pending swap"]
    P -- "Undo" --> A
    D -- "Close / Escape" --> R2["Review: table shows pending swaps"]
    R2 -- "Give feedback" --> D
    R2 -- "Approve blueprint" --> X["Existing approve flow"]
```

Checkpoint 1 is otherwise unchanged: accepting only adds a pending swap; Approve blueprint decides.
The conversation stays while the user is on the Blueprint tab of this run (close and reopen keeps
it); leaving the tab, Refresh blueprint, or approving drops it. **Start a new conversation** drops
it on demand.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Review action bar | Blueprint tab | `blueprint-tab-page` + `review-action-bar` | New **Give feedback** button before Approve |
| Discussion dialog | none (dialog on the Blueprint tab) | `blueprint-tab-page` + `blueprint-discussion-dialog` | Conversation, change cards, composer |

## 4. Errors and recovery

Errors show as an entry in the conversation; pending swaps and Approve are never affected.

| Situation (status / code) | What the user sees | Action |
|---|---|---|
| 400 `BlueprintDiscussion.MessageEmpty` / `.MessageTooLong` | Field error under the message: ProblemDetails `errors.message` text | Edit, send |
| 400 `BlueprintDiscussion.TooManyTurns` | Limit note (copy §5); composer disabled | Start a new conversation |
| 400 `.EarlierTurnInvalid` / `.PendingSwapInvalid` / other 400 | "The conversation could not be sent. Start a new conversation to try again." + **Start a new conversation** | Start over |
| 409 `Planning.RunNotAwaitingReview` / `Planning.NoBlueprintYet` | "This blueprint is no longer waiting for review." | Close |
| 503 `BlueprintDiscussion.LlmNotConfigured` | "The AI model is not set up, so the discussion is not available. You can still swap choices and approve." | Close |
| 503 `.LlmUnavailable` (incl. timeout) | "The AI model did not answer. Try again." + **Try again** | Retry same message |
| 503 `.InvalidModelResponse` | "The AI model gave an answer that could not be used. Try again or rephrase." + **Try again** | Retry or rephrase |
| 404 run or project | "This planning run no longer exists." | Close |
| Network error | "Could not reach the server. Try again." + **Try again** | Retry |

## 5. Screens

### 5.1 Review action bar (`review-action-bar`, changed)

```
wide:   | 3 of 6 reviewed · 1 swap pending   [Give feedback] [Approve blueprint] |
<600px: | 3 of 6 reviewed · 1 swap pending                                          |
        | [ Give feedback ]  [ Approve blueprint ]                              |
```

New output `discuss`; button **Give feedback** (secondary, before the primary in DOM and visual
order), disabled while `busy` (applying). Input `discussionAvailable` (from the blueprint's
`discussionLimits !== null`; plan [blueprint-chat-limits](../plans/blueprint-chat-limits.md)):
when false and not busy, the button is `unavailable` (`aria-disabled`, stays focusable, ignores
activation) and a note below the buttons, referenced by `aria-describedby`, reads "Feedback is
available while the blueprint waits for review." Below 600 px the bar wraps: the progress text takes the
full first line, the two buttons share the second line (each `flex: 1`, 44 px tall, labels wrap,
never truncate). At 320 px: no horizontal scroll. On dialog close, focus returns to this button.

### 5.2 Discussion dialog (`blueprint-discussion-dialog`, Dialog size `lg`)

```
+----------------------------------------------------------------------+
| Discuss the blueprint                                         (h2)   |
|----------------------------------------------------------------------|
| Ask why a choice was made or say what you would change. Your         |
| messages, the blueprint and the pool's skill names are sent to the   |
| AI model. Accepted changes become pending swaps until you approve.   |
| (conversation list, newest last)                                     |
|  You: Why Kubernetes? We have no one who runs it.                    |
|  ReqMapper: Kubernetes was chosen because the requirements ask for   |
|  auto-scaling. A managed container service also scales...            |
|  1 proposed change                                                   |
|  +----------------------------------------------------------------+  |
|  | Hosting                                                (h4)    |  |
|  | Replace Kubernetes with Azure Container Apps                   |  |
|  | Skill: [Azure]  (users) 3 people in the pool hold this skill   |  |
|  | Tag if accepted: Pool-aligned                                  |  |
|  | Runs containers without managing a cluster.                    |  |
|  |                                                   [Accept]     |  |
|  +----------------------------------------------------------------+  |
|  (info) A change to Backend was left out: Backend is Mandated by     |
|  your requirements. Use Swap Backend if you need to replace it.      |
| Your message                                                         |
| [______________________________________________]  [Send]             |
| 7 more messages in this conversation.                                |
|----------------------------------------------------------------------|
|                          [Start a new conversation]  [Close]         |
+----------------------------------------------------------------------+
```

**Regions** (reading order): intro (`aria-describedby`); conversation `<ol aria-label="Discussion">`;
composer `<form>` (label "Your message", text area, 3 rows, grows to 6); turns note; footer.

**Answer entry**: "ReqMapper:" + `answer` as plain text (`white-space: pre-line`; never HTML or
Markdown). Then "{n} proposed changes" / "1 proposed change" when `proposedChanges` is not empty.

**Change card** (`blueprint-change-card`, one per `proposedChanges[]` item, API order): `layer` as
`h4`; "Replace {currentTechnology} with {technology}"; "Skill:" + skill chip `skillName`; holders
line from `poolHolderCount` (icon `users`, "{n} people in the pool hold this skill", "1 person …
holds"; 0 → icon `warning` + "0 people in the pool hold this skill"); "Tag if accepted:" + the
origin label for `originIfAccepted`; when `potentialGap`, icon `warning` + "Potential skill gap"
(text carries the meaning); `reason`. Button **Accept** (`aria-label="Accept {technology} for
{layer}"`). Once accepted (the draft holds a swap for `layer` with this `technology` and
`skillName`): text "Accepted. Pending until you approve." and the button becomes **Undo**
(`aria-label="Undo {technology} for {layer}"`); focus stays on the same button. Accepting a card
for a layer that already has a pending swap replaces that swap (existing rule: one swap per layer);
other cards for that layer then show **Accept** again. Cards of earlier replies stay usable.

**Left-out note** (one per entry of `mandatedLayersLeftOut`): Inline alert, info, copy above.

**Components**

| Component | Kind | Inputs (field) | Outputs |
|---|---|---|---|
| `blueprint-tab-page` | page | `BlueprintDiscussionStore`, `BlueprintReviewStore` | open/close, `ask`, `retry`, `startOver`; accept → `blueprint.swapChoice`, undo → `blueprint.undoSwap` |
| `review-action-bar` | presentational | + `busy` (existing) | + `discuss` |
| `blueprint-discussion-dialog` | presentational | `open`, `chat` (`BlueprintChatView`) | `sent(message)`, `retried`, `startedOver`, `accepted(ProposedBlueprintChange)`, `undone(layer)`, `closed` |
| `blueprint-change-card` | presentational | `change` (`ProposedBlueprintChange`), `accepted` | `accepted`, `undone` |
| `BlueprintDiscussionStore` | store | `PlanningApiService.discussBlueprint`, `BlueprintReviewStore.swaps` | `chat` view |

**States**

| State | When | Shown |
|---|---|---|
| Unavailable | blueprint `discussionLimits` is null or missing | dialog not rendered; Give feedback unavailable with its note (§5.1); no guessed limits |
| Empty | no message yet | "No messages yet. For example: Why was Kubernetes chosen? or We cannot use Java; what else fits?"; hint and `maxlength` from `discussionLimits.maxMessageCharacters`; turns note "Up to {maxTurns} messages in this conversation." |
| Asking | request in flight | Send busy "Sending…"; row "ReqMapper is thinking…"; text area read-only; cards still usable |
| Populated | 200 | answer + cards + left-out notes |
| Answer only | 200, `proposedChanges: []` | answer, no cards |
| Error | §4 | entry with copy and its button (Try again only on the newest error) |
| Limit reached | `remainingTurns = 0` or `TooManyTurns` | composer disabled; note "This conversation has reached its message limit. Accept a change, or start a new conversation." |

**Keyboard and focus**: on open, focus goes to the message field (or the limit note when the limit
is reached). Tab order: cards' Accept/Undo (oldest first), Try again, message field, Send, Start a
new conversation, Close. Enter sends; Shift+Enter adds a line. After a reply, focus stays in the
message field and the newest entry scrolls into view. Escape closes (also while asking: the
request is cancelled and the unanswered message is removed from the conversation). A visually
hidden `role="status"` region in the dialog announces "Answer ready, {n} proposed changes.", the
error copy, "{technology} for {layer} accepted. {n} swaps pending." and "{layer} change undone."
The answer text is not announced in full. Targets ≥ 24 px (44 px below 600 px); nothing hover-only.

**Responsive**: ≥ 600 px Dialog `lg`. Below 600 px full screen; cards stack, Accept/Undo full width
44 px; composer stacks (field above, Send full width); footer buttons wrap; chips and long names
wrap. No horizontal scroll at 320 px.

**Copy**: button "Give feedback"; title "Discuss the blueprint"; Send / "Sending…"; "Start a new
conversation"; turns note before the first answer "Up to {remainingTurns} messages in this
conversation." ("Up to 1 message …"), after an answer "{remainingTurns} more messages in this
conversation." ("1 more message"); hint "Up to {maxMessageCharacters} characters." The limits
come from the blueprint's `discussionLimits`, then from each answer; the web holds no default.

## 6. Acceptance checklist

- [ ] Give feedback sits before Approve, disabled while applying; wraps to its own line < 600 px.
- [ ] Every state and §4 error renders with its copy and action.
- [ ] Card shows layer, current → new, skill, holders, tag if accepted, gap, reason from the DTO.
- [ ] Accept adds a pending swap (table and count update after close); Undo removes it.
- [ ] Mandated layers never get a card; the left-out note names them.
- [ ] Keyboard order, focus and announcements as 5.2; Enter sends, Shift+Enter breaks a line.
- [ ] 320 px: full-screen dialog, stacked cards and composer, no horizontal scroll.

Design-system changes: none. Reuses Dialog `lg`, Button, Form field (text area), Skill chip,
Inline alert (info), icons `users` and `warning`.
