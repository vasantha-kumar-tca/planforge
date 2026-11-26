---
paths:
  - "src/web/**"
---

# Angular coding standard

Formatting: Prettier. Lint: `eslint.config.js` (type-aware, strict). TypeScript and template
type checking are strict. Never weaken these with `// eslint-disable`, `as any`, `!`, or
`@ts-ignore`; fix the types.

## Structure

```
src/web/src/app/
  core/                 singletons used app-wide: API client config, interceptors, error handling, layout
  shared/               reusable presentational UI (no services injected, no HTTP), pipes, utilities
  features/<feature>/   one folder per feature, lazy-loaded from app.routes.ts
    <feature>.routes.ts
    data-access/        <feature>-api.service.ts (HTTP), <feature>.store.ts (signal state), models
    pages/              routed container components ("smart"): inject stores, handle navigation
    components/         presentational components ("dumb"): inputs/outputs only
```

- Features never import from other features. Shared code moves to `shared/` or `core/`.
- File names: kebab-case with type suffix (`resource-list.component.ts`,
  `resource-pool-api.service.ts`, `resource-pool.store.ts`, `resource.model.ts`).
- One component/service/class per file.

## Components

- Standalone, `ChangeDetectionStrategy.OnPush`, separate `.html` and `.scss` files
  (inline templates only for trivial components under ~10 lines).
- Use `input()`, `input.required()`, `output()`, `model()`, `viewChild()`. Not decorators.
- Use `inject()` for dependencies, not constructor parameters.
- Built-in control flow (`@if`, `@for` with `track`, `@switch`). No structural directives.
- Presentational components contain no business logic and no HTTP. Container (page) components
  orchestrate; they do not format data — use `computed()` or pipes.
- Templates call only signals and pure pipes; no method calls that compute data.
- Accessibility is required: labelled form controls, semantic elements, keyboard access
  (the template accessibility lint rules are on).

## State and data

- Local and feature state in **signals** (`signal`, `computed`, `linkedSignal`, `resource`/
  `httpResource`). A feature store is an `@Injectable()` class exposing read-only signals and
  intention-revealing methods (`loadPool()`, `assignTask()`), never a writable signal.
- RxJS only where streams are genuinely needed (live agent progress via SSE, debounced
  search). Convert at the edge with `toSignal`. No manual `subscribe` without
  `takeUntilDestroyed`.
- All HTTP goes through a feature `*-api.service.ts`. Components never inject `HttpClient`.
- API models in `models/` are TypeScript `interface`s matching the API contract exactly;
  map to view models in the store if the UI needs a different shape.
- Never use `any`. Use `unknown` and narrow.

## Styling

- SCSS per component; global tokens (colours, spacing) in `src/styles.scss` as CSS custom
  properties. No hard-coded colours in components.
- No `::ng-deep`, no `!important`.

## Testing (Vitest)

See `.claude/rules/testing.md`. Every component, store and service has a `.spec.ts` next to it.
