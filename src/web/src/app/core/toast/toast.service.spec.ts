import { TestBed } from '@angular/core/testing';
import {
  TOAST_DURATION_LONG_MS,
  TOAST_DURATION_MS,
  TOAST_RESUME_MIN_MS,
  ToastService,
} from './toast.service';

describe('ToastService', () => {
  let toasts: ToastService;

  beforeEach(() => {
    vi.useFakeTimers();
    toasts = TestBed.inject(ToastService);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('starts with no toast', () => {
    expect(toasts.toast()).toBeNull();
  });

  it('shows a standard toast and closes it after 6 seconds', () => {
    toasts.show('Saved changes to Atlas.');

    expect(toasts.toast()?.text).toBe('Saved changes to Atlas.');
    expect(toasts.toast()?.kind).toBe('standard');

    vi.advanceTimersByTime(TOAST_DURATION_MS - 1);
    expect(toasts.toast()).not.toBeNull();

    vi.advanceTimersByTime(1);
    expect(toasts.toast()).toBeNull();
  });

  it('keeps a long text for 10 seconds', () => {
    toasts.show('x'.repeat(101));

    vi.advanceTimersByTime(TOAST_DURATION_MS);
    expect(toasts.toast()).not.toBeNull();

    vi.advanceTimersByTime(TOAST_DURATION_LONG_MS - TOAST_DURATION_MS);
    expect(toasts.toast()).toBeNull();
  });

  it('replaces the visible toast and restarts the timer', () => {
    toasts.show('First.');
    vi.advanceTimersByTime(4000);

    const second = toasts.show('Second.');
    vi.advanceTimersByTime(4000);

    expect(toasts.toast()?.id).toBe(second);
    expect(toasts.toast()?.text).toBe('Second.');
  });

  it('ignores dismiss for a toast that was already replaced', () => {
    const first = toasts.show('First.');
    toasts.show('Second.');

    toasts.dismiss(first);

    expect(toasts.toast()?.text).toBe('Second.');
  });

  it('dismisses the current toast by its id', () => {
    const id = toasts.show('Saved.');

    toasts.dismiss(id);

    expect(toasts.toast()).toBeNull();
  });

  describe('pause and resume', () => {
    it('stops the countdown while paused', () => {
      toasts.show('Saved.');
      toasts.pause();

      vi.advanceTimersByTime(TOAST_DURATION_LONG_MS);

      expect(toasts.toast()).not.toBeNull();
    });

    it('continues with the time that was left', () => {
      toasts.show('Saved.');
      vi.advanceTimersByTime(1000);
      toasts.pause();
      vi.advanceTimersByTime(30000);
      toasts.resume();

      vi.advanceTimersByTime(TOAST_DURATION_MS - 1000 - 1);
      expect(toasts.toast()).not.toBeNull();

      vi.advanceTimersByTime(1);
      expect(toasts.toast()).toBeNull();
    });

    it('never leaves less than the resume minimum', () => {
      toasts.show('Saved.');
      vi.advanceTimersByTime(TOAST_DURATION_MS - 500);
      toasts.pause();
      toasts.resume();

      vi.advanceTimersByTime(TOAST_RESUME_MIN_MS - 1);
      expect(toasts.toast()).not.toBeNull();

      vi.advanceTimersByTime(1);
      expect(toasts.toast()).toBeNull();
    });

    it('starts a toast shown during a pause only when the pause ends', () => {
      toasts.pause();
      toasts.show('Saved.');

      vi.advanceTimersByTime(TOAST_DURATION_LONG_MS);
      expect(toasts.toast()).not.toBeNull();

      toasts.resume();
      vi.advanceTimersByTime(TOAST_DURATION_MS);
      expect(toasts.toast()).toBeNull();
    });
  });

  describe('persistent toast', () => {
    it('stays until it is dismissed and carries its action', () => {
      const run = vi.fn();
      const id = toasts.show('Removed.', { action: { label: 'Undo', run } });

      vi.advanceTimersByTime(TOAST_DURATION_LONG_MS * 3);

      expect(toasts.toast()?.kind).toBe('persistent');
      expect(toasts.toast()?.action?.label).toBe('Undo');

      toasts.dismiss(id);
      expect(toasts.toast()).toBeNull();
    });
  });
});
