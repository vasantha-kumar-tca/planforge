import { type DocumentRow, rowFromDocument, uploadingRow } from '../../data-access/document-row';
import { document } from '../../testing/projects.testing';
import { actionsOf, fileNameSegments, statusViewOf } from './document-row-view';

function stored(overrides: Partial<DocumentRow> = {}, status = document()): DocumentRow {
  return { ...rowFromDocument(status), ...overrides };
}

describe('statusViewOf', () => {
  it('shows an upload as running with its percentage', () => {
    const row = { ...uploadingRow('u', 'a.txt', 10), percent: 35 };

    expect(statusViewOf(row)).toMatchObject({
      kind: 'running',
      label: 'Uploading',
      percentage: 35,
      progressLabel: 'Upload progress for a.txt',
      detail: null,
    });
  });

  it('shows a queued document as waiting, without a bar', () => {
    expect(statusViewOf(stored({}, document({ status: 'Queued' })))).toMatchObject({
      kind: 'waiting',
      label: 'Queued',
      percentage: null,
    });
  });

  it('shows extraction with its percentage', () => {
    const row = stored({ percent: 60 }, document({ status: 'Extracting', fileName: 'a.md' }));

    expect(statusViewOf(row)).toMatchObject({
      kind: 'running',
      percentage: 60,
      progressLabel: 'Extraction progress for a.md',
    });
  });

  it.each(['Checking', 'Chunking'] as const)('shows %s as text only', (status) => {
    const view = statusViewOf(stored({ percent: 50 }, document({ status })));

    expect(view).toMatchObject({ kind: 'running', label: status, percentage: null });
  });

  it('shows a ready document with its chunk count', () => {
    expect(statusViewOf(stored({}, document({ status: 'Ready', chunkCount: 12 })))).toMatchObject({
      kind: 'done',
      label: 'Ready · 12 chunks',
    });
  });

  it('shows the failure message of a failed document', () => {
    const failed = document({ status: 'Failed', failure: { code: 'X', message: 'Not UTF-8.' } });

    expect(statusViewOf(stored({}, failed))).toMatchObject({
      kind: 'failed',
      label: 'Failed',
      detail: 'Not UTF-8.',
    });
  });
});

describe('actionsOf', () => {
  it('offers only Cancel while uploading', () => {
    expect(actionsOf(uploadingRow('u', 'a.txt', 10))).toEqual(['cancel']);
  });

  it('offers Retry then Remove for a never-stored row that can be retried', () => {
    const row = {
      ...uploadingRow('u', 'a.txt', 10),
      stage: 'failed' as const,
      retrySource: { kind: 'text' as const, text: 'x' },
    };

    expect(actionsOf(row)).toEqual(['retry', 'remove']);
  });

  it('offers only Remove for a never-stored row that cannot be retried', () => {
    expect(actionsOf({ ...uploadingRow('u', 'a.txt', 10), stage: 'failed' })).toEqual(['remove']);
  });

  it('offers Preview before Delete for a stored row that is live', () => {
    expect(actionsOf(stored())).toEqual(['preview', 'delete']);
  });

  it.each(['lost', 'refreshing', 'refreshFailed'] as const)(
    'offers Preview, then Refresh status, then Delete when progress is %s',
    (liveProgress) => {
      expect(actionsOf(stored({ liveProgress }))).toEqual(['preview', 'refresh', 'delete']);
    },
  );
});

describe('fileNameSegments', () => {
  it('splits after an underscore, a dot and a hyphen, keeping every character', () => {
    expect(fileNameSegments('a_b-c.d')).toEqual(['a_', 'b-', 'c.', 'd']);
  });

  it('keeps a name without separators in one piece', () => {
    expect(fileNameSegments('README')).toEqual(['README']);
  });
});
