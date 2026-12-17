# UX spec: External tools visibility

- **Status**: Draft (Gate 1)
- **Plan**: External tools visibility; contract in [the plan's §3](../plans/external-tools-visibility.md#3-contracts)
- **Module**: Guided Planning Wizard (run panel, blueprint, risks) and a new Settings page
- **Builds on**: [planning-run.md](planning-run.md) (run panel, blueprint review),
  [design-system.md](design-system.md) (patterns), [ADR 0047](../adr/0047-external-tool-calls-stream-live-and-usage-is-stored-with-results.md)

## 1. Users and jobs

- User roles (from the backlog item): delivery manager, architect, team lead.
- "When I watch a plan being made, I want to see each lookup an agent makes, so I can tell
  looked-up facts from the model's own knowledge."
- "When I review a blueprint or its risks, I want to see how many external calls each step made
  and which pages it cited, so I can audit what the plan relied on."
- "Before a demo, I want to see whether Microsoft Learn is reachable and which agent may use
  which tool, so I know what the run will do."

## 2. Journey

```mermaid
flowchart LR
    Nav["Sidebar: Settings"] --> S["Settings: LLM endpoints + External tools"]
    P["Project: Start planning"] --> R["Run panel: stage lines + call lines"]
    R --> B["Blueprint tab: usage summary + badged links"]
    B --> C1{{"Checkpoint 1: approve?"}}
    C1 -- approve --> R
    R --> PT["Plan tab: risk usage summary + badged links"]
```

Nothing here changes checkpoint 1 or 2: the summary is read-only context next to the review.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Settings | `/settings` | `features/settings/pages/settings-page` | Read-only status of LLM endpoints and external tools |
| Run panel (changed) | `/projects/:id/blueprint` (existing) | existing `blueprint-tab-page` | Live call lines under the running stage |
| Blueprint tab (changed) | existing | `blueprint-tab-page` | Usage summary above the table; badged links in choice details |
| Plan tab risks (changed) | existing | `plan-tab-page` | Usage summary above the risk list; badged links |

## 4. Errors and recovery

| Situation | What the user sees | What they can do |
|---|---|---|
| `GET /api/integrations/external-tools` fails (network, 500) | Error state in the External tools card only: "Could not load the external tools status." | **Try again** reloads that card; the LLM card is independent |
| `GET /api/integrations/llm-endpoints` fails | Error state in the LLM card only (existing copy) | **Try again** |
| Probe still running (`probe: Running` or `Pending`) | Card: "Checking…" per server, with no check time | Reload the page later; no re-probe button (out of scope) |
| Server unreachable at startup | Status chip "Unreachable" (danger tone, icon) with "Checked {checkedAt}" and the reason category | Nothing in the UI; plans still run, summary shows "Source unavailable" |
| No server configured | Card empty state: "No external tools are configured. Agents use only their own knowledge." | Nothing; configuration is out of scope |
| Stream drops mid-run | Existing "Reconnecting…" status; call lines already shown stay; lines missed while away are not replayed | Wait; the stored summary is complete after the step |
| Old plan without a summary | No summary block (not an empty one) | Nothing |

## 5. Screens

### 5.1 Settings (`/settings`, `pages/settings-page/`)

```
+--------------------------------------------------------------------+
| Settings                                                            |
| How PlanForge reaches language models and external sources.         |
+--------------------------------------------------------------------+
| Language model endpoints                       [status chip summary]|
|  Profile   Endpoint host   Model   Status        Checked            |
|  default   litellm:4000    gpt-x   (✓ Reachable) 08 Dec, 09:14      |
+--------------------------------------------------------------------+
| External tools                                                      |
|  Microsoft Learn   On   (✓ Reachable)   Checked 08 Dec, 09:14       |
|  learn.microsoft.com                                                |
|  Agent                 Allowed tools                                |
|  Solution Architect    microsoft_docs_search, microsoft_docs_fetch  |
|  Gap & Risk Reviewer   microsoft_docs_search, microsoft_docs_fetch  |
|  (! ) Not offered by the server: microsoft_code_sample_search       |
+--------------------------------------------------------------------+
```

**Regions**: page header (title and one-line intro); LLM card; External tools card, one block
per server (`<section>` with `<h3>` = `displayName`).

**Components**
| Component | Kind | Inputs (DTO field) | Outputs |
|---|---|---|---|
| `settings-page` | page (smart) | `SettingsStore`: `llmStatus`, `externalTools`, per-card `loading`/`error` | `retryLlm()`, `retryExternalTools()` |
| `llm-endpoints-card` | presentational, `features/settings/components/` | `status` (`LlmEndpointStatusResponse`), `loading`, `error` | `retry` |
| `external-tools-card` | presentational, same folder | `status` (`ExternalToolsStatusResponse`), `loading`, `error` | `retry` |

Inside the external tools card: `displayName`, `host`, `isOn` ("On"/"Off" text), `status` as a
`status-chip` (Reachable → success, Unreachable → danger, Pending → neutral "Checking…"),
`checkedAt` formatted with the app's date pipe, `reason` as muted text, `agents[]` as a
two-column definition table (`agentDisplayName`, `tools` joined with ", "), `missingTools[]`
as a warning line (warning icon + text) only when non-empty.

**States** (per card, independently)
| State | When | What is shown |
|---|---|---|
| Loading | request in flight | `loading-state` "Loading external tools…" |
| Empty | `servers` is empty | `empty-state`: "No external tools are configured. Agents use only their own knowledge." |
| Error | request failed | `error-state` "Could not load the external tools status." + **Try again** |
| Populated | servers present | the layout above |

**Interactions**: Try again → store reloads that card only.

**Keyboard and focus**: tab order is sidebar, then each card's Try again button when shown.
Nothing else on the page is interactive. After a retry the Try again button is replaced by the loading state, so focus moves to the
card's heading (`h2`, `tabindex="-1"`); the card's
`role="status"` region announces "External tools loaded" or the error.

**Responsive**: cards stack full width at every size; under 600 px the agent table becomes a
list (agent name as a bold line, tools beneath).

**Copy**: title "Settings"; intro "How PlanForge reaches language models and external
sources."; card headings "Language model endpoints", "External tools"; "On", "Off";
"Checked {date}"; "Not offered by the server: {tools}".

### 5.2 Run panel call lines (inside the existing run panel, `external-call-lines`)

```
  ● Designing the tech blueprint                     Running
    Solution Architect is drafting…  (agent draft, existing)
    External calls
    ✓ Solution Architect searched Microsoft Learn: "Azure Service Bus"
    … Solution Architect is fetching from Microsoft Learn: learn.microsoft.com/azure/...
    ⊘ Refused: Solution Architect, Microsoft Learn: host not allowed (example.com)
```

One `<ul>` per stage that has calls, under that stage's agent draft, heading "External calls"
(visually a small label). One `<li>` per call, keyed by `agentName` + `callNumber`, replaced in
place when the status changes.

Line copy per `status` (`{agent}` = `agentDisplayName`, `{source}` = `sourceDisplayName`,
`{target}` shown in quotes for a search and plain for a page path):
| Status | Icon | Text |
|---|---|---|
| Running | `more` (static ellipsis, no animation) | "{agent} is searching {source}: "{target}"" or "{agent} is fetching from {source}: {target}" |
| Done | check | "{agent} searched {source}: "{target}"" / "{agent} read a page on {source}: {target}" |
| Refused | `ban` (new) | "Refused: {agent}, {source}: {refusal text}" + target if present |
| Failed | warning | "Failed: {agent} could not reach {source}" |
| TimedOut | `clock` (new) | "Timed out: {source} did not answer {agent} in time" |

Search vs fetch wording comes from `toolKind` (`Search`, `Fetch`, `Other`; Other → "{agent}
called {source} ({toolName})"). Refusal text: UrlNotAllowed "host not allowed", BudgetUsedUp
"call limit for this step reached", ArgumentTooLong "request too long", HiddenCharacter
"request contained hidden characters", UnsupportedArgument "request could not be checked".

**States**: no list when the stage has no calls (Testing: nothing ever renders). Lines stay
after the stage completes until the panel's existing draft clears; they are not restored after
a page reload (display only).

**Keyboard and ARIA**: lines are not focusable. The list is not a live region (too chatty); the
existing polite stage region gains one announcement per finished call status only for Refused
("External call refused") so screen-reader users hear the exception, not every lookup.

**Responsive**: lines wrap; the target never truncates beyond the API's cap.

### 5.3 Usage summary (`external-tools-summary`, blueprint tab and plan tab)

```
+------------------------------------------------------------------+
| External sources (now "References", collapsible; see note below) |
| Solution Architect · Microsoft Learn: 3 calls, 1 refused, 0 failed|
| Pages cited: 2                                                    |
|  - Azure Service Bus overview  [External · Microsoft Learn]       |
|  - Queues, topics and subscriptions  [External · Microsoft Learn] |
| (!) Gap & Risk Reviewer · Microsoft Learn: source unavailable     |
+------------------------------------------------------------------+
```

Inputs: `externalTools` (`ExternalToolUsageResponse | null`) and `citedPages`
(`ExternalReference[]`). Rendered only when `externalTools` is not null. Per source line:
"{agentDisplayName} · {sourceDisplayName}: {calls} calls, {refused} refused, {failed} failed";
when `unavailable` is true the line is "source unavailable" with the warning icon and
`--color-status-warning`. "Pages cited: {citedPages.length}" then `source-links` with the
cited pages (0 → "No pages cited."). Placed above `rm-blueprint-table` (below run warnings)
and above `rm-risk-findings-list`. Heading `<h3>` "External sources".

**Update (2026-12-17)**: the heading is now **"References"** and the block is collapsible
(native `<details>`, collapsed by default). The collapsed summary reads "References · 4 pages
cited", "References · no pages cited" or "References · source unavailable". See
[architecture-diagram.md §6c](architecture-diagram.md).

**States**: populated or absent; the parent page's loading and error states cover it.

### 5.4 External source badge (shared, inside `source-links`)

Each link item: `Title ↗` then the badge "External · {sourceDisplayName}". Accessible text on
the link: "{title}, external source: {sourceDisplayName} (opens in a new tab)"; the badge
itself is `aria-hidden="true"` so it is read once. Pattern in
[design-system.md, External source badge](design-system.md#external-source-badge).

## 6. Acceptance checklist

- [ ] Settings: each card renders Loading, Empty, Error and Populated independently with the copy above.
- [ ] Settings: status is a chip with icon and text (Reachable, Unreachable, Checking…), never colour alone; "On"/"Off" is text.
- [ ] Settings: Try again is keyboard reachable, keeps focus, and the result is announced.
- [ ] Settings: no URL query, API key or header name appears in the DOM (only `host`).
- [ ] Settings: below 600 px the agent table renders as a list.
- [ ] Run panel: a call line appears per call with icon + text; a status change replaces the line in place.
- [ ] Run panel: Refused lines are announced once; other lines are not live-announced.
- [ ] Run panel: with no calls, no "External calls" list renders.
- [ ] Summary: absent when `externalTools` is null; counts and "source unavailable" shown as text with the warning icon.
- [ ] Badge: every `source-links` item shows "External · {source}" and the link's accessible name contains "external source".
- [ ] Badge, chip and icons meet the contrasts in the design system in light and dark.

## 7. Open questions

1. Show the search phrase at all? It comes from the user's requirements document. Default:
   yes, capped at 80 characters (gate decision).
2. "On" means at least one agent has granted tools; there is no `Enabled` switch in
   configuration. Acceptable?
3. Risk review call lines appear only during a planning run, not for the on-demand review.
