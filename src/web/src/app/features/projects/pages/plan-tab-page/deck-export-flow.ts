import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { FileDownload } from '../../../../core/files/file-download';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { PlanStore } from '../../data-access/plan.store';
import { PlanApiService } from '../../data-access/plan-api.service';
import { type OverflowMenuItem } from '../../../../shared/ui/overflow-menu/overflow-menu';
import { type DeckTone } from '../../models/deck.model';

export const DECK_FALLBACK_NOTICE =
  'Deck downloaded with standard wording: the AI summary was not available, so the narrative uses fixed text. All figures are from the plan.';
export const DECK_NO_PLAN_HINT = 'Export is available once a plan exists.';

/** The menu entries; each id is a `tone` the API knows. */
export const DECK_MENU_ITEMS: readonly OverflowMenuItem[] = [
  { id: 'executive', label: 'Executive deck' },
  { id: 'technical', label: 'Technical deck' },
];

/** The menu only emits its own ids, so anything but "technical" is the executive deck. */
export function deckToneOf(id: string): DeckTone {
  return id === 'technical' ? 'technical' : 'executive';
}

const NOT_FOUND_MESSAGE = 'This plan version no longer exists. Reload the plan and try again.';
const REJECTED_MESSAGE = 'The deck could not be exported. Try again.';
const NOT_INSTALLED_MESSAGE = 'Deck export is not available on this server.';
const UNREACHABLE_MESSAGE = 'The deck could not be exported. Check your connection and try again.';

const HTTP_BAD_REQUEST = 400;
const HTTP_NOT_FOUND = 404;
const HTTP_SERVICE_UNAVAILABLE = 503;

function errorMessageOf(error: unknown): string {
  const status = error instanceof HttpErrorResponse ? error.status : 0;
  switch (status) {
    case HTTP_NOT_FOUND:
      return NOT_FOUND_MESSAGE;
    case HTTP_BAD_REQUEST:
      return REJECTED_MESSAGE;
    case HTTP_SERVICE_UNAVAILABLE:
      return NOT_INSTALLED_MESSAGE;
    default:
      return UNREACHABLE_MESSAGE;
  }
}

/**
 * Exporting the version on screen as a deck: the request, the file save and what the page shows
 * afterwards (an error, the fixed-wording notice, or the "Deck downloaded" toast). Errors never use
 * a toast. The API builds the deck; nothing is decided here. Provided by the Plan tab page.
 */
@Injectable()
export class DeckExportFlow {
  private readonly api = inject(PlanApiService);
  private readonly files = inject(FileDownload);
  private readonly plan = inject(PlanStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly pending = signal(false);
  private readonly failure = signal<string | null>(null);
  private readonly fallback = signal(false);

  readonly menuItems = DECK_MENU_ITEMS;
  readonly fallbackNotice = DECK_FALLBACK_NOTICE;
  readonly noPlanHint = DECK_NO_PLAN_HINT;
  readonly busy = this.pending.asReadonly();
  /** The message for the page's alert slot; null when the last export did not fail. */
  readonly error = this.failure.asReadonly();
  /** True when the last deck was saved with the fixed wording. */
  readonly usedFallback = this.fallback.asReadonly();

  /** The result of an export belongs to the version it was made for: another version clears it. */
  watchVersion(): void {
    const versionId = computed(() => this.plan.plan()?.versionId ?? null);
    effect(() => {
      versionId();
      untracked(() => {
        this.clear();
      });
    });
  }

  /** Exports the version on screen; does nothing when there is none. */
  async exportShown(projectId: string, toneId: string): Promise<void> {
    const versionId = this.plan.plan()?.versionId;
    if (versionId !== undefined) {
      await this.export(projectId, versionId, deckToneOf(toneId));
    }
  }

  async export(projectId: string, versionId: string, tone: DeckTone): Promise<void> {
    if (this.pending()) {
      return;
    }
    this.clear();
    this.pending.set(true);
    this.announcer.announce(`Exporting the ${tone} deck.`);
    try {
      const deck = await firstValueFrom(this.api.downloadDeck(projectId, versionId, tone));
      this.files.save(deck.blob, deck.fileName);
      if (deck.narrative === 'Fallback') {
        this.fallback.set(true);
        this.announcer.announce(`Deck downloaded: ${deck.fileName}. ${this.fallbackNotice}`);
      } else {
        this.announcer.announce(`Deck downloaded: ${deck.fileName}`, 'success');
      }
    } catch (error: unknown) {
      this.failure.set(errorMessageOf(error));
    } finally {
      this.pending.set(false);
    }
  }

  /** Forgets the last result, for the next export or another version on screen. */
  clear(): void {
    this.failure.set(null);
    this.fallback.set(false);
  }
}
