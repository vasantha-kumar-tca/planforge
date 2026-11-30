import { DOCUMENT } from '@angular/common';
import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { DocumentRowsStore } from './document-rows.store';

/**
 * Leaving the project page stops uploads that are still running, so the person is asked first.
 * It holds the question (for the page's dialog) and warns the browser before the tab closes, but
 * only while something is uploading. Provided by the project page.
 */
@Injectable()
export class UploadLeaveGuard {
  private readonly rows = inject(DocumentRowsStore);
  private readonly document = inject(DOCUMENT);
  private readonly pending = signal<((canLeave: boolean) => void) | null>(null);

  readonly isAsking = computed(() => this.pending() !== null);
  readonly message = computed(() => {
    const uploading = this.rows.uploadingRows();
    const only = uploading.at(0);
    const subject =
      uploading.length === 1 && only !== undefined
        ? `${only.fileName} is still uploading.`
        : `${String(uploading.length)} files are still uploading.`;
    return `${subject} If you leave, those uploads stop and the files are not added. Documents already being processed carry on.`;
  });

  constructor() {
    effect((onCleanup) => {
      if (this.rows.uploadingRows().length > 0) {
        const warnBeforeUnload = (event: Event): void => {
          event.preventDefault();
        };
        this.document.defaultView?.addEventListener('beforeunload', warnBeforeUnload);
        onCleanup(() => {
          this.document.defaultView?.removeEventListener('beforeunload', warnBeforeUnload);
        });
      }
    });
  }

  /** Resolves at once when nothing is uploading; otherwise when the person picks Stay or Leave. */
  canLeave(): boolean | Promise<boolean> {
    if (this.rows.uploadingRows().length === 0) {
      return true;
    }
    return new Promise<boolean>((resolve) => {
      this.pending.set(resolve);
    });
  }

  stay(): void {
    this.settle(false);
  }

  leave(): void {
    this.settle(true);
  }

  private settle(canLeave: boolean): void {
    this.pending.update((resolve) => {
      resolve?.(canLeave);
      return null;
    });
  }
}
