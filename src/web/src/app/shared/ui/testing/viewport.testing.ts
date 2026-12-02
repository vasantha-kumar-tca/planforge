import { DESKTOP_QUERY, MEDIUM_AND_UP_QUERY, WIDE_PANEL_QUERY, WIDE_QUERY } from '../media-query';

type Listener = (event: MediaQueryListEvent) => void;
type Viewport = 'narrow' | 'medium' | 'wide' | 'desktop' | 'column';

interface StubbedQuery {
  readonly query: string;
  readonly listeners: Set<Listener>;
}

const VIEWPORT_RANK: Readonly<Record<Viewport, number>> = {
  narrow: 0,
  medium: 1,
  wide: 2,
  desktop: 3,
  column: 4,
};

/** The smallest viewport that matches each known query. */
const MINIMUM_VIEWPORT_BY_QUERY: ReadonlyMap<string, Viewport> = new Map<string, Viewport>([
  [MEDIUM_AND_UP_QUERY, 'medium'],
  [WIDE_QUERY, 'wide'],
  [DESKTOP_QUERY, 'desktop'],
  [WIDE_PANEL_QUERY, 'column'],
]);

let currentViewport: Viewport = 'narrow';
const stubbedQueries = new Set<StubbedQuery>();

function matchesQuery(query: string, viewport: Viewport = currentViewport): boolean {
  const minimum = MINIMUM_VIEWPORT_BY_QUERY.get(query);
  return minimum !== undefined && VIEWPORT_RANK[viewport] >= VIEWPORT_RANK[minimum];
}

/**
 * Spec helper (excluded from the application build). jsdom has no `matchMedia`, so this installs a
 * stand-in that answers the width queries: `'narrow'` (under 600px) matches none, `'medium'`
 * (600 to 959px) matches the medium query, `'wide'` (960 to 1023px) also the wide query,
 * `'desktop'` (1024 to 1199px) also the desktop query, `'column'` (1200px and up) all of them.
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
