---
name: add-signal-store
description: Frontend-dev recipe for a ReqMapper Angular feature store built on signals - private writable state, public read-only signals and computed selectors, intention-revealing methods calling the feature API service, loading and error state, optimistic updates where safe, route-level provision, and Vitest specs.
context: fork
agent: frontend-dev
---

# Add a signal store

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Location: `features/<feature>/data-access/<feature>.store.ts`.

## Shape

```ts
interface ResourcePoolState {
  readonly members: readonly TeamMember[];
  readonly status: 'idle' | 'loading' | 'loaded' | 'error';
  readonly error: string | null;
}

@Injectable()
export class ResourcePoolStore {
  private readonly api = inject(ResourcePoolApiService);
  private readonly state = signal<ResourcePoolState>({ members: [], status: 'idle', error: null });

  readonly members = computed(() => this.state().members);
  readonly isLoading = computed(() => this.state().status === 'loading');
  readonly error = computed(() => this.state().error);
  readonly seniorCount = computed(() => ...);

  async load(): Promise<void> { ... }
  async addMember(input: NewTeamMember): Promise<void> { ... }
}
```

## Rules

- One private `signal` for state; update immutably with `update()`. Never expose a writable
  signal or the raw state.
- Methods are named after user intentions (`approveBlueprint`, `reassignTask`), not CRUD on
  fields.
- HTTP only through the feature API service. Convert observables with `firstValueFrom` for
  one-shot calls, or `toSignal`/`rxResource`/`httpResource` where streaming or reactive reloads
  are needed.
- API errors become user-readable `error` state (map ProblemDetails `title`/`detail`), never
  thrown into templates.
- Optimistic updates only when easily reversible, with rollback on failure.
- Provide the store in the feature route's `providers`, not `providedIn: 'root'`, so state is
  scoped to the feature.

## Spec

Mock the API service; assert signals after each method for success, error and loading
transitions; assert computed selectors.

## Verify

`npm run lint`, `npm run test:ci`, `npm run build`.
