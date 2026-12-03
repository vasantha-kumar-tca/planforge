import { Injectable, signal } from '@angular/core';

/** How long a standard toast stays, and how long when its text is long (WCAG 2.2.1). */
export const TOAST_DURATION_MS = 6000;
export const TOAST_DURATION_LONG_MS = 10000;
/** After a pause the toast stays at least this long, so the user can still read it. */
export const TOAST_RESUME_MIN_MS = 2000;
/** Text longer than this many characters gets the long duration. */
const LONG_TEXT_LENGTH = 100;

export type ToastKind = 'standard' | 'persistent';

export interface ToastAction {
  readonly label: string;
  readonly run: () => void;
}

export interface ToastOptions {
  readonly kind?: ToastKind;
  readonly action?: ToastAction;
}

export interface Toast {
  readonly id: number;
  readonly text: string;
  readonly kind: ToastKind;
  readonly action: ToastAction | null;
}

/**
 * The one toast an action can show once it succeeded (docs/ux/design-system.md, Toast). At most
 * one is visible: a new toast replaces the current one. The service owns the timer and its pause;
 * it never announces, because the owning page already puts the same text in its polite status
 * region.
 */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly current = signal<Toast | null>(null);
  private nextId = 1;
  private timer: ReturnType<typeof setTimeout> | undefined;
  private timerStartedAt = 0;
  private remainingMs = 0;
  private paused = false;

  readonly toast = this.current.asReadonly();

  /** Shows the toast and returns its id; a standard toast closes itself after a few seconds. */
  show(text: string, options: ToastOptions = {}): number {
    const action = options.action ?? null;
    const kind: ToastKind = action === null ? (options.kind ?? 'standard') : 'persistent';
    const id = this.nextId++;
    this.stopTimer();
    this.current.set({ id, text, kind, action });
    this.remainingMs = kind === 'standard' ? durationFor(text) : 0;
    this.startTimer();
    return id;
  }

  /** Closes the toast with this id; does nothing when it was already replaced or closed. */
  dismiss(id: number): void {
    if (this.current()?.id !== id) {
      return;
    }
    this.stopTimer();
    this.remainingMs = 0;
    this.current.set(null);
  }

  /** Stops the countdown (pointer or focus is on the toast, or the tab is hidden). */
  pause(): void {
    if (this.paused) {
      return;
    }
    this.paused = true;
    if (this.timer !== undefined) {
      this.remainingMs = Math.max(this.remainingMs - (Date.now() - this.timerStartedAt), 0);
      this.stopTimer();
    }
  }

  /** Continues the countdown with the time that was left, but at least the resume minimum. */
  resume(): void {
    if (!this.paused) {
      return;
    }
    this.paused = false;
    if (this.current()?.kind === 'standard') {
      this.remainingMs = Math.max(this.remainingMs, TOAST_RESUME_MIN_MS);
      this.startTimer();
    }
  }

  private startTimer(): void {
    const toast = this.current();
    if (this.paused || toast?.kind !== 'standard') {
      return;
    }
    this.timerStartedAt = Date.now();
    this.timer = setTimeout(() => {
      this.dismiss(toast.id);
    }, this.remainingMs);
  }

  private stopTimer(): void {
    clearTimeout(this.timer);
    this.timer = undefined;
  }
}

function durationFor(text: string): number {
  return text.length > LONG_TEXT_LENGTH ? TOAST_DURATION_LONG_MS : TOAST_DURATION_MS;
}
