---
name: consume-agent-stream
description: Frontend-dev recipe for showing live agent progress and streamed chat in the ReqMapper Angular app - consuming the API's Server-Sent Events stream for planning progress and What-If chat responses, mapping events to store state, reconnect and completion handling, cleanup on destroy, and testing without a real server.
context: fork
agent: frontend-dev
---

# Consume the agent progress stream

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

The API streams `PlanningProgress` events (run ID, stage, agent name, message, percent) and
What-If chat chunks as Server-Sent Events. Match the event names and payloads to the backend
contract you were given; if none was given, stop and ask.

## 1. Stream service: `features/planning/data-access/planning-stream.service.ts`

- Wrap `EventSource` (GET streams) or `fetch` with a `ReadableStream` reader (POST streams such
  as chat) in an `Observable<PlanningEvent>` that:
  - parses each event's JSON into a typed discriminated union
    (`{ type: 'progress' | 'stage-completed' | 'checkpoint' | 'error' | 'done', ... }`),
  - completes on `done`, errors on `error`,
  - closes the connection in its teardown.
- No business logic; just transport and parsing. Unknown event types are ignored and logged
  once with `console.error` in development only.

## 2. Store integration

The planning store subscribes when a run starts, folds events into state (`steps`, `currentAgent`,
`percent`, `checkpoint`), and stops on completion. Use `takeUntilDestroyed` or explicit
unsubscribe in the store's teardown. The page shows a step list with the active agent and
announces changes politely for screen readers (`aria-live="polite"`).

## 3. Chat streaming (What-If)

Append chunks to the current assistant message signal; render text only (no `innerHTML`).
Disable the input while a response streams; allow cancel (abort controller).

## 4. Tests

Fake the transport: a test double that emits a scripted sequence of events (including error and
early close). Assert the store's signals after each event and that the connection is closed on
completion and on destroy. No timers beyond `fixture.whenStable()`.

## Verify

`npm run lint`, `npm run test:ci`, `npm run build`.
