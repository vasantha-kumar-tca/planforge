import { DestroyRef, type Signal, inject, signal } from '@angular/core';

/**
 * The medium breakpoint of the design system (docs/ux/design-system.md, "Breakpoints"). It
 * mirrors `$breakpoint-medium` in src/styles/_breakpoints.scss: a media query in TypeScript
 * cannot read a Sass variable, so the two must change together.
 */
export const MEDIUM_AND_UP_QUERY = '(min-width: 600px)';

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
