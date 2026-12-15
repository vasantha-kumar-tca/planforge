import {
  type DocumentProgressEvent,
  type DocumentStatus,
  type RequirementsDocument,
} from '../models/document.model';

/** The stages a row can show: the API's statuses plus the client-only `uploading`. */
export type RowStage =
  'uploading' | 'queued' | 'checking' | 'extracting' | 'chunking' | 'ready' | 'failed';

/** What a never-stored row needs to try again: the file, or the pasted text. */
export type UploadSource =
  { readonly kind: 'file'; readonly file: File } | { readonly kind: 'text'; readonly text: string };

/** Whether the row follows the live stream, lost it, or is asking the API for its status. */
export type LiveProgress = 'live' | 'lost' | 'refreshing' | 'refreshFailed';

/**
 * One line of the Documents list. A stored document and a local upload look the same to the
 * list; `documentId` is null until the API has accepted the file. `key` never changes, so the
 * row keeps its place and focus when an upload becomes a stored document.
 */
export interface DocumentRow {
  readonly key: string;
  readonly documentId: string | null;
  readonly fileName: string;
  /** Size of the stored document, or of the file or text being sent while uploading. */
  readonly sizeBytes: number;
  readonly stage: RowStage;
  /** Whole percent while uploading or extracting, otherwise null. */
  readonly percent: number | null;
  readonly chunkCount: number | null;
  readonly failureMessage: string | null;
  /** Set on a never-stored row that failed because the network failed. */
  readonly retrySource: UploadSource | null;
  readonly liveProgress: LiveProgress;
}

const STAGE_OF_STATUS: Readonly<Record<DocumentStatus, RowStage>> = {
  Queued: 'queued',
  Checking: 'checking',
  Extracting: 'extracting',
  Chunking: 'chunking',
  Ready: 'ready',
  Failed: 'failed',
};

const PROCESSING_STAGES: readonly RowStage[] = ['queued', 'checking', 'extracting', 'chunking'];

/** True while the API is still working on a stored document, so a stream should be open. */
export function isProcessing(row: DocumentRow): boolean {
  return row.documentId !== null && PROCESSING_STAGES.includes(row.stage);
}

/**
 * True when the API has the document, so Preview can ask it. The server decides what can be
 * shown (a .pptx still opens the dialog so the file can be downloaded), so the format is ignored.
 */
export function canPreview(row: DocumentRow): boolean {
  return row.documentId !== null;
}

export function rowFromDocument(document: RequirementsDocument, key = document.id): DocumentRow {
  return {
    key,
    documentId: document.id,
    fileName: document.fileName,
    sizeBytes: document.sizeBytes,
    stage: STAGE_OF_STATUS[document.status],
    percent: null,
    chunkCount: document.chunkCount,
    failureMessage: document.failure?.message ?? null,
    retrySource: null,
    liveProgress: 'live',
  };
}

/** A row for a file or paste whose request is in flight. */
export function uploadingRow(key: string, fileName: string, sizeBytes: number): DocumentRow {
  return {
    key,
    documentId: null,
    fileName,
    sizeBytes,
    stage: 'uploading',
    percent: 0,
    chunkCount: null,
    failureMessage: null,
    retrySource: null,
    liveProgress: 'live',
  };
}

/** The bytes the request will carry: the file's size, or the UTF-8 length of pasted text. */
export function sizeOfSource(source: UploadSource): number {
  return source.kind === 'file' ? source.file.size : new TextEncoder().encode(source.text).length;
}

/** Each event replaces stage, percent, chunk count and failure; nothing is merged. */
export function applyProgress(row: DocumentRow, event: DocumentProgressEvent): DocumentRow {
  return {
    ...row,
    stage: STAGE_OF_STATUS[event.status],
    percent: event.percent,
    chunkCount: event.chunkCount,
    failureMessage: event.failure?.message ?? null,
    liveProgress: 'live',
  };
}

/** A fresh read of the stored document replaces what the row knew, keeping its place. */
export function applyDocument(row: DocumentRow, document: RequirementsDocument): DocumentRow {
  return rowFromDocument(document, row.key);
}
