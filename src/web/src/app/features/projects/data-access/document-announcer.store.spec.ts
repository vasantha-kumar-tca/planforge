import { TestBed } from '@angular/core/testing';
import { ToastService } from '../../../core/toast/toast.service';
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

  it('shows only successes as a toast, never notices', () => {
    const toast = TestBed.inject(ToastService);
    const show = vi.spyOn(toast, 'show');

    announcer.announce('a.txt is ready: 3 chunks.', 'success');
    now += 100;
    announcer.announce('b.txt failed: Not UTF-8.');

    expect(show).toHaveBeenCalledTimes(1);
    expect(show).toHaveBeenCalledWith('a.txt is ready: 3 chunks.');
    expect(announcer.message()).toBe('a.txt is ready: 3 chunks. b.txt failed: Not UTF-8.');
  });

  it('shows no toast for a notice on its own', () => {
    const show = vi.spyOn(TestBed.inject(ToastService), 'show');

    announcer.announce('Live progress lost for a.txt.');

    expect(show).not.toHaveBeenCalled();
  });
});
