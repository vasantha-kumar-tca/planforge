import { MEDIUM_AND_UP_QUERY } from '../media-query';

type Listener = (event: MediaQueryListEvent) => void;
type Viewport = 'narrow' | 'wide';

interface StubbedQuery {
  readonly query: string;
  readonly listeners: Set<Listener>;
}

let currentViewport: Viewport = 'narrow';
const stubbedQueries = new Set<StubbedQuery>();

function matchesQuery(query: string): boolean {
  return query === MEDIUM_AND_UP_QUERY && currentViewport === 'wide';
}

/**
 * Spec helper (excluded from the application build). jsdom has no `matchMedia`, so this installs a
 * stand-in that answers the medium breakpoint query only: `'wide'` matches it, `'narrow'` does not.
 * Call it before the component under test is created. `src/test-setup.ts` installs `'narrow'`.
 *
 * Calling it again after a query list was created behaves like resizing the window: every
 * registered `change` listener of a query whose match state flips is notified.
 */
export function setViewport(viewport: Viewport): void {
  const changed = [...stubbedQueries].filter(
    ({ query }) => matchesQuery(query) !== (viewport === 'wide' && query === MEDIUM_AND_UP_QUERY),
  );
  currentViewport = viewport;

  window.matchMedia = (query: string): MediaQueryList => {
    const stubbed: StubbedQuery = { query, listeners: new Set<Listener>() };
    stubbedQueries.add(stubbed);
    const list: Partial<MediaQueryList> = {
      media: query,
      get matches(): boolean {
        return matchesQuery(query);
      },
      addEventListener: (_type: string, listener: EventListenerOrEventListenerObject): void => {
        stubbed.listeners.add(listener as Listener);
      },
      removeEventListener: (_type: string, listener: EventListenerOrEventListenerObject): void => {
        stubbed.listeners.delete(listener as Listener);
      },
    };
    return list as MediaQueryList;
  };

  for (const { query, listeners } of changed) {
    const event = { matches: matchesQuery(query), media: query } as MediaQueryListEvent;
    for (const listener of [...listeners]) {
      listener(event);
    }
  }
}

/** How many `change` listeners are currently registered on the stubbed query lists. */
export function registeredMediaListenerCount(): number {
  return [...stubbedQueries].reduce((total, { listeners }) => total + listeners.size, 0);
}
