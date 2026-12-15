import { document, progress } from '../testing/projects.testing';
import {
  applyDocument,
  applyProgress,
  canPreview,
  isProcessing,
  rowFromDocument,
  sizeOfSource,
  uploadingRow,
} from './document-row';

describe('document rows', () => {
  it('can preview a row the API stored, whatever its stage', () => {
    expect(canPreview(rowFromDocument(document({ status: 'Failed' })))).toBe(true);
    expect(canPreview(rowFromDocument(document({ status: 'Queued' })))).toBe(true);
  });

  it('cannot preview a row that is still being uploaded', () => {
    expect(canPreview(uploadingRow('u', 'a.md', 1))).toBe(false);
  });

  it.each([
    ['Queued', 'queued'],
    ['Checking', 'checking'],
    ['Extracting', 'extracting'],
    ['Chunking', 'chunking'],
    ['Ready', 'ready'],
    ['Failed', 'failed'],
  ] as const)('maps the API status %s to the stage %s', (status, stage) => {
    expect(rowFromDocument(document({ status })).stage).toBe(stage);
  });

  it('builds a stored row that keeps the id as its key', () => {
    const row = rowFromDocument(document({ id: 'd7', fileName: 'brief.md', chunkCount: 3 }));

    expect(row).toMatchObject({
      key: 'd7',
      documentId: 'd7',
      fileName: 'brief.md',
      chunkCount: 3,
      percent: null,
      failureMessage: null,
      liveProgress: 'live',
    });
  });

  it('carries the stored failure message', () => {
    const row = rowFromDocument(
      document({ status: 'Failed', failure: { code: 'X', message: 'Not UTF-8.' } }),
    );

    expect(row.failureMessage).toBe('Not UTF-8.');
  });

  it('keeps the stored size, and measures a file or pasted text by its bytes', () => {
    expect(rowFromDocument(document({ sizeBytes: 77 })).sizeBytes).toBe(77);
    expect(sizeOfSource({ kind: 'file', file: new File(['abcd'], 'a.txt') })).toBe(4);
    expect(sizeOfSource({ kind: 'text', text: 'é' })).toBe(2);
  });

  it('starts an upload at 0 % with no document id', () => {
    expect(uploadingRow('upload-1', 'big.txt', 10)).toMatchObject({
      key: 'upload-1',
      documentId: null,
      stage: 'uploading',
      percent: 0,
    });
  });

  it.each([
    ['Queued', true],
    ['Checking', true],
    ['Extracting', true],
    ['Chunking', true],
    ['Ready', false],
    ['Failed', false],
  ] as const)('says a stored %s document is processing: %s', (status, expected) => {
    expect(isProcessing(rowFromDocument(document({ status })))).toBe(expected);
  });

  it('never says a local upload is processing', () => {
    expect(isProcessing(uploadingRow('u', 'a.txt', 10))).toBe(false);
  });

  it('replaces stage, percent, chunk count and failure with each event', () => {
    const row = rowFromDocument(document({ status: 'Checking', chunkCount: null }));

    const next = applyProgress(row, progress({ status: 'Extracting', percent: 45 }));

    expect(next).toMatchObject({ stage: 'extracting', percent: 45, chunkCount: null });
    expect(next.key).toBe(row.key);
  });

  it('marks a row live again when an event arrives', () => {
    const lost = { ...rowFromDocument(document()), liveProgress: 'lost' } as const;

    expect(applyProgress(lost, progress()).liveProgress).toBe('live');
  });

  it('keeps the key and place when a stored document replaces an upload', () => {
    const upload = uploadingRow('upload-1', 'a.txt', 10);

    const stored = applyDocument(
      upload,
      document({ id: 'd9', status: 'Queued', fileName: 'a.txt' }),
    );

    expect(stored).toMatchObject({ key: 'upload-1', documentId: 'd9', stage: 'queued' });
  });
});
