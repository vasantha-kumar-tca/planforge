import { DestroyRef, type Signal, inject, signal } from '@angular/core';

/**
 * The medium breakpoint of the design system (docs/ux/design-system.md, "Breakpoints"). It
 * mirrors `$breakpoint-medium` in src/styles/_breakpoints.scss: a media query in TypeScript
 * cannot read a Sass variable, so the two must change together.
 */
export const MEDIUM_AND_UP_QUERY = '(min-width: 600px)';

/**
 * Mirrors `$breakpoint-wide` (1024px); unrelated to `WIDE_QUERY`. From here the sidebar can be
 * expanded; below it the sidebar is a rail.
 */
export const DESKTOP_QUERY = '(min-width: 1024px)';

/** `$breakpoint-wide-panel`: from here the details panel is a column instead of a sheet. */
export const WIDE_PANEL_QUERY = '(min-width: 1200px)';

/** `$breakpoint-source`: from here the source pane sits beside the table. */
export const SOURCE_QUERY = '(min-width: 1440px)';

/** `$breakpoint-ultrawide`: from here ultra-wide spacing applies. */
export const ULTRAWIDE_QUERY = '(min-width: 1920px)';

/**
 * The width from which the plan's task breakdown is a table; below it each task is a card
 * (docs/ux/planning-run.md, section 5.8, "Responsive"). It is not a design-system breakpoint, so
 * no Sass variable mirrors it: only TypeScript decides between table and cards.
 */
export const WIDE_QUERY = '(min-width: 960px)';

/**
 * A signal that is true while the media query matches. Lists use it to render one structure at a
 * time (a table from 600px, a record list below) instead of rendering both and hiding one with
 * CSS, so assistive technology reads each record once. Call it in an injection context.
 */
export function matchesMedia(query: string): Signal<boolean> {
  const mediaQueryList = window.matchMedia(query);
  const matches = signal(mediaQueryList.matches);
  const update = (event: MediaQueryListEvent): void => {
    matches.set(event.matches);
  };
  mediaQueryList.addEventListener('change', update);
  inject(DestroyRef).onDestroy(() => {
    mediaQueryList.removeEventListener('change', update);
  });
  return matches.asReadonly();
}
