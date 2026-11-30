import { Injectable, signal } from '@angular/core';

/** Messages announced within this many milliseconds of each other are read as one. */
const JOIN_WINDOW_MS = 1000;

/**
 * `success` is also shown in the visible success panel; `notice` (a failure, a lost stream, a
 * "now uploading") is only spoken, because a green panel would be the wrong signal for it.
 */
export type AnnouncementKind = 'success' | 'notice';

function join(previous: string, text: string, joins: boolean): string {
  return joins && previous !== '' ? `${previous} ${text}` : text;
}

/**
 * The text of the page's polite status region. Messages that arrive within a second of each
 * other are joined, in order, so a screen reader reads them together instead of dropping one.
 * It never carries percentages. Provided by the feature route.
 */
@Injectable()
export class DocumentAnnouncer {
  private readonly everything = signal('');
  private readonly successes = signal('');
  private lastAnnouncedAt = Number.NEGATIVE_INFINITY;

  /** Everything announced: goes into the hidden live region. */
  readonly message = this.everything.asReadonly();
  /** Only the success messages, for the visible panel; empty when there are none. */
  readonly successMessage = this.successes.asReadonly();

  announce(text: string, kind: AnnouncementKind = 'notice'): void {
    const now = Date.now();
    const joins = now - this.lastAnnouncedAt < JOIN_WINDOW_MS;
    this.everything.update((previous) => join(previous, text, joins));
    this.successes.update((previous) =>
      kind === 'success' ? join(previous, text, joins) : joins ? previous : '',
    );
    this.lastAnnouncedAt = now;
  }

  clear(): void {
    this.everything.set('');
    this.successes.set('');
    this.lastAnnouncedAt = Number.NEGATIVE_INFINITY;
  }
}
