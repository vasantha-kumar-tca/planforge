import { TestBed } from '@angular/core/testing';
import { DocumentAnnouncer } from './document-announcer.store';

describe('DocumentAnnouncer', () => {
  let announcer: DocumentAnnouncer;
  let now: number;

  beforeEach(() => {
    now = 10_000;
    vi.spyOn(Date, 'now').mockImplementation(() => now);
    TestBed.configureTestingModule({ providers: [DocumentAnnouncer] });
    announcer = TestBed.inject(DocumentAnnouncer);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('starts empty', () => {
    expect(announcer.message()).toBe('');
  });

  it('shows a message', () => {
    announcer.announce('Uploading a.txt.');

    expect(announcer.message()).toBe('Uploading a.txt.');
  });

  it('joins messages within a second, in order', () => {
    announcer.announce('a.txt is ready: 3 chunks.');
    now += 900;
    announcer.announce('b.txt failed: Not UTF-8.');

    expect(announcer.message()).toBe('a.txt is ready: 3 chunks. b.txt failed: Not UTF-8.');
  });

  it('replaces the message after a second', () => {
    announcer.announce('first');
    now += 1000;
    announcer.announce('second');

    expect(announcer.message()).toBe('second');
  });

  it('clears the message and forgets the join window', () => {
    announcer.announce('first');

    announcer.clear();
    announcer.announce('second');

    expect(announcer.message()).toBe('second');
  });

  it('keeps notices out of the success message', () => {
    announcer.announce('a.txt is ready: 3 chunks.', 'success');
    now += 100;
    announcer.announce('b.txt failed: Not UTF-8.');

    expect(announcer.message()).toBe('a.txt is ready: 3 chunks. b.txt failed: Not UTF-8.');
    expect(announcer.successMessage()).toBe('a.txt is ready: 3 chunks.');
  });

  it('has no success message after a notice on its own', () => {
    announcer.announce('Live progress lost for a.txt.');

    expect(announcer.successMessage()).toBe('');
  });
});
