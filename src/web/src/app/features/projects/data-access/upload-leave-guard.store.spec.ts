import { TestBed } from '@angular/core/testing';
import { uploadingRow } from './document-row';
import { DocumentRowsStore } from './document-rows.store';
import { UploadLeaveGuard } from './upload-leave-guard.store';

describe('UploadLeaveGuard', () => {
  let guard: UploadLeaveGuard;
  let rows: DocumentRowsStore;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [DocumentRowsStore, UploadLeaveGuard] });
    guard = TestBed.inject(UploadLeaveGuard);
    rows = TestBed.inject(DocumentRowsStore);
  });

  it('lets the person go at once when nothing is uploading', () => {
    expect(guard.canLeave()).toBe(true);
    expect(guard.isAsking()).toBe(false);
  });

  it('asks while a file is uploading and resolves false on Stay', async () => {
    rows.append(uploadingRow('u1', 'big.txt', 10));

    const decision = guard.canLeave();

    expect(guard.isAsking()).toBe(true);
    expect(guard.message()).toContain('big.txt is still uploading.');
    guard.stay();
    expect(await decision).toBe(false);
    expect(guard.isAsking()).toBe(false);
  });

  it('resolves true on Leave and counts several uploads', async () => {
    rows.append(uploadingRow('u1', 'a.txt', 10));
    rows.append(uploadingRow('u2', 'b.txt', 10));

    const decision = guard.canLeave();
    guard.leave();

    expect(guard.message()).toContain('2 files are still uploading.');
    expect(await decision).toBe(true);
  });

  it('warns the browser before the tab closes only while uploading', () => {
    const unload = (): Event => {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event;
    };
    TestBed.tick();
    expect(unload().defaultPrevented).toBe(false);

    rows.append(uploadingRow('u1', 'big.txt', 10));
    TestBed.tick();

    expect(unload().defaultPrevented).toBe(true);
  });
});
