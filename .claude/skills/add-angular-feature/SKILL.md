---
name: add-angular-feature
description: Recipe for adding a ReqMapper Angular feature in src/web - lazy-loaded feature folder, typed API models and api service, signal store, smart page and presentational components, routing, and Vitest specs. Use for the Resource Pool manager, planning wizard steps, allocation dashboard, what-if chat, or any new screen.
context: fork
agent: frontend-dev
---

# Add an Angular feature

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Example: `resource-pool`. Replace names. Read `.claude/rules/angular.md` first. Run commands
from `src/web`.

## 1. Structure

```
src/app/features/resource-pool/
  resource-pool.routes.ts
  data-access/
    resource.model.ts              interfaces matching the API DTOs exactly
    resource-pool-api.service.ts   HttpClient calls only, returns typed observables/resources
    resource-pool.store.ts         signal state + intention-revealing methods
  pages/
    resource-pool-page/            routed container: injects the store, wires components
  components/
    resource-table/                presentational: input() / output() only
    resource-form/
```

Generate components with the CLI so schematics apply (OnPush, SCSS):
`npx ng generate component features/resource-pool/components/resource-table`.

## 2. Data access

- Models: `interface` per DTO, same field names and types as the API response.
- API service: `@Injectable({ providedIn: 'root' })`, `inject(HttpClient)`, base URL `/api/...`
  (the dev proxy forwards to the API). No state, no UI concerns.
- Store: `@Injectable()` provided at the feature route level. Private writable signals; public
  `readonly` signals and `computed()` selectors (`members`, `isLoading`, `error`); methods
  such as `load()`, `add(member)`. Errors become state, not thrown into templates.

## 3. Pages and components

- Page: `inject(ResourcePoolStore)`, passes signals to components, handles their outputs by
  calling store methods. No formatting logic in the template.
- Components: `input.required<...>()`, `output<...>()`, no injected services. Accessible
  markup (labels, buttons not divs, keyboard access).

## 4. Routing

- `resource-pool.routes.ts` exports `RESOURCE_POOL_ROUTES` with `providers: [ResourcePoolStore]`.
- In `app.routes.ts`: `{ path: 'resources', loadChildren: () => import('./features/resource-pool/resource-pool.routes').then(m => m.RESOURCE_POOL_ROUTES) }`.

## 5. Specs (next to each file)

- API service: `provideHttpClient()`, `provideHttpClientTesting()`; assert URL, method, body.
- Store: with a mocked API service; test signals after each method, including error state.
- Components: render with inputs, assert DOM, trigger user actions, assert outputs.
- Page: with a stub store; assert wiring.

## 6. Verify

`npm run lint`, `npm run test:ci`, `npm run build` all green.
