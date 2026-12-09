/** The two decks the API builds (plan day10-presentation-deck, section 3). The ids are the `tone` query values. */
export type DeckTone = 'executive' | 'technical';

/** `Fallback` when the deck text is the fixed wording because the AI summary was not available. */
export type DeckNarrative = 'Agent' | 'Fallback';

/** A deck the API built: the file, its name from `Content-Disposition`, and where the wording came from. */
export interface DeckDownload {
  readonly blob: Blob;
  readonly fileName: string;
  readonly narrative: DeckNarrative;
}
