import { type HttpResponse } from '@angular/common/http';
import { type DeckDownload, type DeckNarrative } from '../models/deck.model';

/** The API names the file; this is only used when a proxy removed the header. */
export const DEFAULT_DECK_FILE_NAME = 'plan-deck.pptx';
export const DECK_NARRATIVE_HEADER = 'ReqMapper-Deck-Narrative';

const ENCODED_NAME = /filename\*\s*=\s*UTF-8''([^;]+)/i;
const PLAIN_NAME = /filename\s*=\s*"?([^";]+)"?/i;

/** Reads `filename*` (UTF-8, percent-encoded) first, then `filename`; null when there is neither. */
export function fileNameFrom(contentDisposition: string | null): string | null {
  if (contentDisposition === null) {
    return null;
  }
  const encoded = ENCODED_NAME.exec(contentDisposition)?.[1];
  if (encoded !== undefined) {
    try {
      return decodeURIComponent(encoded.trim());
    } catch {
      // A malformed escape: the plain name below is the answer for such a header.
    }
  }
  return PLAIN_NAME.exec(contentDisposition)?.[1]?.trim() ?? null;
}

export function deckFrom(response: HttpResponse<Blob>): DeckDownload {
  const narrative: DeckNarrative =
    response.headers.get(DECK_NARRATIVE_HEADER) === 'Fallback' ? 'Fallback' : 'Agent';
  return {
    blob: response.body ?? new Blob(),
    fileName: fileNameFrom(response.headers.get('Content-Disposition')) ?? DEFAULT_DECK_FILE_NAME,
    narrative,
  };
}
