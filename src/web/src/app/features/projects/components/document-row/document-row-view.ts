import { type ProcessingKind } from '../../../../shared/ui/processing-status/processing-status';
import { type DocumentRow, type RowStage } from '../../data-access/document-row';
import { chunkCountLabel } from '../../data-access/projects-messages';

/** What `rm-processing-status` shows for a row: the stage as words, a bar only when measurable. */
export interface RowStatusView {
  readonly kind: ProcessingKind;
  readonly label: string;
  readonly percentage: number | null;
  readonly progressLabel: string;
  readonly detail: string | null;
}

const STAGE_LABELS: Readonly<Record<RowStage, string>> = {
  uploading: 'Uploading',
  queued: 'Queued',
  checking: 'Checking',
  extracting: 'Extracting',
  chunking: 'Chunking',
  ready: 'Ready',
  failed: 'Failed',
};

function kindOf(stage: RowStage): ProcessingKind {
  switch (stage) {
    case 'queued':
      return 'waiting';
    case 'ready':
      return 'done';
    case 'failed':
      return 'failed';
    default:
      return 'running';
  }
}

function progressLabelOf(row: DocumentRow): string {
  return row.stage === 'uploading'
    ? `Upload progress for ${row.fileName}`
    : `Extraction progress for ${row.fileName}`;
}

/** Only uploading and extracting have a number worth showing; every other stage is text only. */
function percentageOf(row: DocumentRow): number | null {
  return row.stage === 'uploading' || row.stage === 'extracting' ? row.percent : null;
}

export function statusViewOf(row: DocumentRow): RowStatusView {
  const stageLabel = STAGE_LABELS[row.stage];
  return {
    kind: kindOf(row.stage),
    label:
      row.stage === 'ready' ? `${stageLabel} · ${chunkCountLabel(row.chunkCount)}` : stageLabel,
    percentage: percentageOf(row),
    progressLabel: progressLabelOf(row),
    detail: row.stage === 'failed' ? row.failureMessage : null,
  };
}

/**
 * A file name in pieces that may break across lines: each piece ends at an underscore, a dot or a
 * hyphen, where a long name reads best when it wraps. The template puts a `<wbr>` after each.
 */
export function fileNameSegments(fileName: string): string[] {
  return fileName.split(/(?<=[_.-])/);
}

export type RowAction = 'preview' | 'cancel' | 'retry' | 'remove' | 'refresh' | 'delete';

/** The buttons of a row, in tab order. */
export function actionsOf(row: DocumentRow): readonly RowAction[] {
  if (row.stage === 'uploading') {
    return ['cancel'];
  }
  if (row.documentId === null) {
    return row.retrySource === null ? ['remove'] : ['retry', 'remove'];
  }
  return row.liveProgress === 'live' ? ['preview', 'delete'] : ['preview', 'refresh', 'delete'];
}

export const ACTION_LABELS: Readonly<Record<RowAction, string>> = {
  preview: 'Preview',
  cancel: 'Cancel upload',
  retry: 'Retry upload',
  remove: 'Remove',
  refresh: 'Refresh status',
  delete: 'Delete',
};
