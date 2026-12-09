---
name: write-frontend-tests
description: Use when writing Vitest specs beyond a trivial case or running the browser layout audit.
---

# Write frontend tests

Run from `src/web`: `npm run test:ci`. Specs live next to the file under test.

Layout audit (ADR 0036) when the brief asks or visual files changed: from the repo root, serve the app (`npm run start --prefix src/web`, in the background, stop it after), then
`node .claude/tools/preview-shots/audit-app.mjs [url] [--routes projects,skills]` (first
`npm ci --prefix .claude/tools/preview-shots`). Write routes without the leading `/` (Git Bash rewrites it); fixtures also match by name: `--routes clarification,swap-suggestions` audits only the 320 px clarification panel and swap dialog. Never `ls`/`cat` a `node_modules` or lock file there: deny rules block it. Exit 1 lists failed checks C1-C12; report them under `Checks:`.
You have no task-stop tool: stop the server with `netstat -ano` (find the PID listening on :4200), then `taskkill //PID <pid> //T //F` (both allowed as written, no prompt; same for the API on :5080; only PIDs you started).
Pass B (running state; C2 skipped on the blueprint route): `node .claude/tools/preview-shots/audit-app.mjs <baseUrl> --running`. Run the commands as written: no `cd`, no env prefix.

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

## 3. Test data: `src/web/src/app/features/<feature>/testing/`

Factory functions with partial overrides:

```ts
export function aMember(overrides: Partial<TeamMember> = {}): TeamMember {
  return { id: 'm-1', name: 'Asha Rao', weeklyHours: 40, skills: [...], ...overrides };
}
```

Excluded from the production build by living only in spec imports.

## 4. Rules

- Test what the user sees and does; never private members or internal signals.
- Test data through small factory functions (`aMember({...})`) in a `testing/` folder of the
  feature (§3).
- No real HTTP, no arbitrary timeouts; use `fixture.whenStable()`.
- Include at least one accessibility assertion per interactive component (role, label, or
  `aria-*` state).
- A spec that shows a production bug: fix the code, never weaken the spec.

Report under `Checks:`: spec results and the layout audit result when run.
