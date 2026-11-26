---
name: write-frontend-tests
description: Test-engineer skill for ReqMapper Angular tests with Vitest - finding untested behaviour in components, stores, API services and streams, then writing DOM-level component specs, store specs, HttpTestingController service specs and accessibility assertions. Changes specs only.
context: fork
agent: test-engineer
---

# Write frontend tests

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Run from `src/web`: `npm run test:ci`. Specs live next to the file under test.

## 1. Find the gaps

From the acceptance criteria and the changed files, list user-visible behaviours and store
transitions; compare with existing specs; write only what is missing.

## 2. Patterns

| Unit | How |
|---|---|
| Presentational component | `TestBed`, `fixture.componentRef.setInput()`, query the DOM by role/text, trigger events, assert outputs |
| Page (container) | stub the store with signals; assert it renders store state and calls store methods on user actions |
| Store | mocked API service; call methods; assert signals for success, loading, error |
| API service | `provideHttpClient()`, `provideHttpClientTesting()`, `HttpTestingController`: assert URL, method, body; flush responses and ProblemDetails errors |
| Stream service | fake transport emitting a scripted event sequence; assert parsing, completion and teardown |

```ts
it('flags a member above 100% utilisation as overloaded', async () => {
  fixture.componentRef.setInput('member', aMember({ allocatedHours: 44, capacityHours: 40 }));
  await fixture.whenStable();

  expect(screen().getByRole('progressbar').getAttribute('aria-valuenow')).toBe('110');
  expect(screen().getByText(/overloaded/i)).toBeTruthy();
});
```

## 3. Rules

- Test what the user sees and does; never private members or internal signals.
- Test data through small factory functions (`aMember({...})`) in a `testing/` folder of the
  feature (see `create-test-data-builders`).
- No real HTTP, no arbitrary timeouts; use `fixture.whenStable()`.
- Include at least one accessibility assertion per interactive component (role, label, or
  `aria-*` state).
- Change specs and test helpers only; report production bugs instead of fixing them.

Report: specs added, gaps not covered, bugs found, results.
