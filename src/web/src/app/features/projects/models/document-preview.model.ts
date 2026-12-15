/** What a stored document can be shown as. Mirrors the API's `kind` (plan document-preview, section 3). */
export type DocumentPreviewKind = 'Pdf' | 'Word' | 'Text';

export type WordBlockKind = 'Heading' | 'Paragraph' | 'ListItem' | 'Table';

/**
 * One block of a Word file, in document order. Which fields are set depends on `kind`: a Heading
 * has `text` and `level` (1 to 6), a ListItem `text`, `level` (nesting, 0 to 8) and `ordered`, a
 * Paragraph `text`, a Table `rows` (cell text, a cell's paragraphs joined by a line break) and
 * `hasHeaderRow`.
 */
export interface WordBlock {
  readonly kind: WordBlockKind;
  readonly text: string | null;
  readonly level: number | null;
  readonly ordered: boolean | null;
  readonly hasHeaderRow: boolean | null;
  readonly rows: readonly (readonly string[])[] | null;
}

export interface WordPreview {
  readonly blocks: readonly WordBlock[];
  /** True when the file has more blocks than the API sends. */
  readonly isTruncated: boolean;
}

export interface TextPreview {
  readonly text: string;
  /** True when the file has more characters than the API sends. */
  readonly isTruncated: boolean;
}

/** `word` is set only for Word, `text` only for Text; a PDF is fetched with the file call. */
export interface DocumentPreview {
  readonly documentId: string;
  readonly fileName: string;
  readonly kind: DocumentPreviewKind;
  readonly word: WordPreview | null;
  readonly text: TextPreview | null;
}
