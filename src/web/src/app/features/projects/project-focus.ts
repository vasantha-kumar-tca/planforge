import {
  type ElementRef,
  Injectable,
  Injector,
  type Signal,
  afterNextRender,
  inject,
} from '@angular/core';
import { type FileDropZone } from '../../shared/ui/file-drop-zone/file-drop-zone';
import { type DocumentListComponent } from './components/document-list/document-list.component';
import { type RowAction } from './components/document-row/document-row-view';
import { type PasteTextFormComponent } from './components/paste-text-form/paste-text-form.component';
import { type ProjectHeaderComponent } from './components/project-header/project-header.component';
import { DocumentRowsStore } from './data-access/document-rows.store';

/** The parts of the project that can receive focus, as the pages' `viewChild` signals. */
export interface FocusTargets {
  readonly header: Signal<ProjectHeaderComponent | undefined>;
  readonly notFoundHeading: Signal<ElementRef<HTMLElement> | undefined>;
  readonly dropZone: Signal<FileDropZone | undefined>;
  readonly pasteForm: Signal<PasteTextFormComponent | undefined>;
  readonly documentList: Signal<DocumentListComponent | undefined>;
}

/**
 * Where keyboard focus goes on an open project after something changes (WCAG 2.4.3). Every move
 * waits for the next render, because the element to focus may not exist until then. A page says
 * what happened; this class knows where focus belongs. The project frame provides it and attaches
 * the header; the Documents tab attaches its own parts while it is shown and detaches them when
 * it is destroyed, so no `viewChild` signal outlives its page.
 */
@Injectable()
export class ProjectFocus {
  private readonly injector = inject(Injector);
  private readonly rows = inject(DocumentRowsStore);
  private targets: Partial<FocusTargets> = {};

  /** Called by a page with its view children; targets from different pages add up. */
  attach(targets: Partial<FocusTargets>): void {
    this.targets = { ...this.targets, ...targets };
  }

  /** The Documents tab is going away: its parts must not be reached any more. */
  detachDocuments(): void {
    this.attach({ dropZone: undefined, pasteForm: undefined, documentList: undefined });
  }

  afterProjectLoaded(): void {
    this.afterRender(() => {
      const header = this.targets.header?.();
      if (header === undefined) {
        this.targets.notFoundHeading?.()?.nativeElement.focus();
      } else {
        header.focusHeading();
      }
    });
  }

  afterEditClosed(): void {
    this.afterRender(() => {
      this.targets.header?.()?.focusEdit();
    });
  }

  afterPasteHandled(): void {
    this.afterRender(() => {
      this.targets.pasteForm?.()?.focus();
    });
  }

  /**
   * Scrolls the first row added after `countBefore` rows into view in the Documents panel; focus
   * stays where it is (Choose files or Add text).
   */
  revealFirstNewRow(countBefore: number): void {
    this.afterRender(() => {
      const added = this.rows.rows().at(countBefore);
      if (added !== undefined) {
        this.targets.documentList?.()?.reveal(added.key);
      }
    });
  }

  /** On a row's button: after a retry, Cancel upload; after a dialog is cancelled, Delete. */
  onRowAction(key: string, action: RowAction): void {
    this.afterRender(() => {
      this.targets.documentList?.()?.focusAction(key, action);
    });
  }

  /** The refresh button is gone once the row follows the live stream, so Delete takes focus. */
  afterRefreshed(key: string): void {
    this.onRowAction(key, 'delete');
  }

  /** Focus goes to the first button of the row now in that position, else the one before, else Choose files. */
  afterRowGone(position: number): void {
    this.afterRender(() => {
      const remaining = this.rows.rows();
      const next = remaining.at(position) ?? remaining.at(position - 1);
      if (next === undefined) {
        this.targets.dropZone?.()?.focus();
      } else {
        this.targets.documentList?.()?.focusFirstAction(next.key);
      }
    });
  }

  private afterRender(callback: () => void): void {
    afterNextRender(callback, { injector: this.injector });
  }
}
