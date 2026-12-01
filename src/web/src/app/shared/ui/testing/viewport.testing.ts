import { MEDIUM_AND_UP_QUERY, WIDE_PANEL_QUERY } from '../media-query';

type Listener = (event: MediaQueryListEvent) => void;
type Viewport = 'narrow' | 'wide' | 'column';

interface StubbedQuery {
  readonly query: string;
  readonly listeners: Set<Listener>;
}

let currentViewport: Viewport = 'narrow';
const stubbedQueries = new Set<StubbedQuery>();

function matchesQuery(query: string, viewport: Viewport = currentViewport): boolean {
  if (query === MEDIUM_AND_UP_QUERY) {
    return viewport !== 'narrow';
  }
  return query === WIDE_PANEL_QUERY && viewport === 'column';
}

/**
 * Spec helper (excluded from the application build). jsdom has no `matchMedia`, so this installs a
 * stand-in that answers two breakpoint queries: `'narrow'` matches neither, `'wide'` (600 to 1199px)
 * matches the medium query, `'column'` (1200px and up) matches the medium and the wide-panel query.
 * Call it before the component under test is created. `src/test-setup.ts` installs `'narrow'`.
 *
 * Calling it again after a query list was created behaves like resizing the window: every
 * registered `change` listener of a query whose match state flips is notified.
 */
export function setViewport(viewport: Viewport): void {
  const changed = [...stubbedQueries].filter(
    ({ query }) => matchesQuery(query) !== matchesQuery(query, viewport),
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
