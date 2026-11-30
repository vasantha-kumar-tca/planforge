import { TestBed } from '@angular/core/testing';
import { document } from '../testing/projects.testing';
import { rowFromDocument, uploadingRow } from './document-row';
import { DocumentRowsStore } from './document-rows.store';

describe('DocumentRowsStore', () => {
  let store: DocumentRowsStore;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [DocumentRowsStore] });
    store = TestBed.inject(DocumentRowsStore);
  });

  it('starts empty', () => {
    expect(store.rows()).toEqual([]);
  });

  it('replaces all rows', () => {
    store.append(uploadingRow('u1', 'a.txt', 10));

    store.replaceAll([rowFromDocument(document({ id: 'd1' }))]);

    expect(store.rows().map((row) => row.key)).toEqual(['d1']);
  });

  it('appends rows after the stored ones, in the order added', () => {
    store.replaceAll([rowFromDocument(document({ id: 'd1' }))]);

    store.append(uploadingRow('u1', 'a.txt', 10));
    store.append(uploadingRow('u2', 'b.txt', 10));

    expect(store.rows().map((row) => row.key)).toEqual(['d1', 'u1', 'u2']);
  });

  it('finds a row by key', () => {
    store.append(uploadingRow('u1', 'a.txt', 10));

    expect(store.find('u1')?.fileName).toBe('a.txt');
    expect(store.find('missing')).toBeUndefined();
  });

  it('updates only the row with that key', () => {
    store.append(uploadingRow('u1', 'a.txt', 10));
    store.append(uploadingRow('u2', 'b.txt', 10));

    store.update('u2', (row) => ({ ...row, percent: 60 }));

    expect(store.rows().map((row) => row.percent)).toEqual([0, 60]);
  });

  it('removes a row by key', () => {
    store.append(uploadingRow('u1', 'a.txt', 10));
    store.append(uploadingRow('u2', 'b.txt', 10));

    store.remove('u1');

    expect(store.rows().map((row) => row.key)).toEqual(['u2']);
  });

  it('lists the rows that are still uploading', () => {
    store.replaceAll([rowFromDocument(document({ id: 'd1' }))]);
    store.append(uploadingRow('u1', 'a.txt', 10));

    expect(store.uploadingRows().map((row) => row.key)).toEqual(['u1']);
  });
});
