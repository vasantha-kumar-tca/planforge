import { Injectable, signal } from '@angular/core';

/** The colour scheme: follow the system, or force light or dark. */
export type Theme = 'light' | 'dark' | 'system';

const STORAGE_KEY = 'reqmapper-theme';
const ORDER: readonly Theme[] = ['light', 'dark', 'system'];

/**
 * The current colour theme. It is stored in `localStorage` and applied as a `data-theme` attribute
 * on `<html>`, which `styles.scss` reads. The inline script in `index.html` applies the saved value
 * before the app loads, so there is no flash of the wrong theme.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly theme = signal<Theme>(this.readStored());

  /** The current theme: `light`, `dark` or `system`. */
  readonly current = this.theme.asReadonly();

  constructor() {
    this.apply(this.theme());
  }

  /** Moves to the next theme in order (Light → Dark → System → …). */
  cycle(): void {
    this.set(ORDER[(ORDER.indexOf(this.theme()) + 1) % ORDER.length]);
  }

  set(theme: Theme): void {
    this.theme.set(theme);
    try {
      window.localStorage.setItem(STORAGE_KEY, theme);
    } catch {
      // Storage can be unavailable (private browsing); the choice still applies for this session.
    }
    this.apply(theme);
  }

  private readStored(): Theme {
    try {
      const stored = window.localStorage.getItem(STORAGE_KEY);
      if (stored === 'light' || stored === 'dark' || stored === 'system') {
        return stored;
      }
    } catch {
      // Fall through to the default.
    }
    return 'system';
  }

  private apply(theme: Theme): void {
    const root = document.documentElement;
    if (theme === 'system') {
      delete root.dataset['theme'];
    } else {
      root.dataset['theme'] = theme;
    }
  }
}
