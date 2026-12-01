---
name: write-frontend-tests
description: Test-engineer skill for Angular Vitest tests - find untested behaviour, write DOM-level component, store, HttpTestingController service specs and accessibility assertions. Specs only.
context: fork
agent: test-engineer
---

# Write frontend tests

## Task

$ARGUMENTS

Run from `src/web`: `npm run test:ci`. Specs live next to the file under test.

Layout audit (ADR 0036) when the brief asks: serve the app (`npm start`, bounded, stop it after), then
`node .claude/tools/preview-shots/audit-app.mjs [url] [--routes /projects,/skills]` (first
`npm ci --prefix .claude/tools/preview-shots`). Exit 1 lists failed checks C1-C12; report them under `Checks:`.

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
