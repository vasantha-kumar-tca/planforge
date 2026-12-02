import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { Router } from '@angular/router';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { FileDropZone } from '../../../../shared/ui/file-drop-zone/file-drop-zone';
import { FitPanel } from '../../../../shared/ui/fit-panel/fit-panel';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import { DocumentListComponent } from '../../components/document-list/document-list.component';
import { PasteTextFormComponent } from '../../components/paste-text-form/paste-text-form.component';
import { PlanningStartPanelComponent } from '../../components/planning-start-panel/planning-start-panel.component';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { DocumentIntakeStore } from '../../data-access/document-intake.store';
import { DocumentLiveProgressStore } from '../../data-access/document-live-progress.store';
import { isProcessing } from '../../data-access/document-row';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { ProjectDetailStore } from '../../data-access/project-detail.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import { formatSize } from '../../format-size';
import { type ProjectTabPage } from '../../project-tab-page';
import { ProjectFocus } from '../../project-focus';

/**
 * The Documents tab. For now it keeps the screen as it was before the redesign, moved here from
 * the project page; the redesigned tab follows (docs/plans/ux-redesign.md, step 13). A project
 * without a run starts planning here; once the API accepted the start, the Blueprint tab shows it.
 */
@Component({
  selector: 'rm-documents-tab-page',
  imports: [
    ConfirmDialog,
    DocumentListComponent,
    FileDropZone,
    FitPanel,
    PasteTextFormComponent,
    PlanningStartPanelComponent,
    ViewLayout,
  ],
  templateUrl: './documents-tab-page.component.html',
  styleUrl: './documents-tab-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DocumentsTabPageComponent implements ProjectTabPage {
  /** Bound from the frame route's `:projectId`. */
  readonly projectId = input.required<string>();

  protected readonly store = inject(ProjectDetailStore);
  protected readonly form = inject(ProjectFormStore);
  protected readonly intake = inject(DocumentIntakeStore);
  protected readonly rows = inject(DocumentRowsStore);
  protected readonly planning = inject(PlanningRunStore);

  protected readonly clearPaste = signal(0);
  protected readonly deletingKey = signal<string | null>(null);

  /** Planning needs at least one document whose text is ready. */
  protected readonly hasReadyDocuments = computed(() =>
    this.rows.rows().some((row) => row.stage === 'ready'),
  );
  /** A project without a run offers to start one; with a run the Blueprint tab has the story. */
  protected readonly canStartPlanning = computed(
    () => this.planning.loadStatus() === 'loaded' && this.planning.run() === null,
  );
  protected readonly acceptedExtensions = computed(
    () => this.form.rules()?.acceptedFileExtensions.join(',') ?? '',
  );
  protected readonly uploadHint = computed(() => {
    const rules = this.form.rules();
    return rules === null
      ? null
      : `Accepted: ${rules.acceptedFileExtensions.join(', ')}. Up to ${formatSize(rules.maxFileBytes)} per file.`;
  });

  protected readonly deletingRow = computed(() => {
    const key = this.deletingKey();
    return key === null ? undefined : this.rows.find(key);
  });
  protected readonly isDeleteOpen = computed(() => this.deletingRow() !== undefined);
  protected readonly deleteHeading = computed(
    () => `Delete ${this.deletingRow()?.fileName ?? ''}?`,
  );
  protected readonly deleteMessage = computed(() => {
    const row = this.deletingRow();
    const base = `The document and its uploaded file will be removed from ${this.store.project()?.name ?? 'this project'}. This cannot be undone.`;
    return row !== undefined && isProcessing(row) ? `${base} Processing stops.` : base;
  });

  private readonly announcer = inject(DocumentAnnouncer);
  private readonly live = inject(DocumentLiveProgressStore);
  private readonly focus = inject(ProjectFocus);
  private readonly router = inject(Router);
  private readonly dropZone = viewChild(FileDropZone);
  private readonly pasteForm = viewChild(PasteTextFormComponent);
  private readonly documentList = viewChild(DocumentListComponent);

  constructor() {
    this.focus.attach({
      dropZone: this.dropZone,
      pasteForm: this.pasteForm,
      documentList: this.documentList,
    });
    inject(DestroyRef).onDestroy(() => {
      this.focus.detachDocuments();
    });
  }

  focusHeading(): void {
    this.documentList()?.focusHeading();
  }

  protected addFiles(files: File[]): void {
    const countBefore = this.rows.rows().length;
    this.intake.addFiles(this.projectId(), files);
    this.focus.revealFirstNewRow(countBefore);
  }

  protected async addPastedText(text: string): Promise<void> {
    const countBefore = this.rows.rows().length;
    const outcome = await this.intake.addPastedText(this.projectId(), text);
    if (outcome === 'accepted') {
      this.clearPaste.update((count) => count + 1);
    }
    this.focus.afterPasteHandled();
    this.focus.revealFirstNewRow(countBefore);
  }

  protected cancelUpload(key: string): void {
    const position = this.positionOf(key);
    this.intake.cancelUpload(key);
    this.focus.afterRowGone(position);
  }

  protected removeRow(key: string): void {
    const position = this.positionOf(key);
    this.intake.removeRow(key);
    this.focus.afterRowGone(position);
  }

  protected retryUpload(key: string): void {
    this.intake.retryUpload(this.projectId(), key);
    this.focus.onRowAction(key, 'cancel');
  }

  protected async refreshStatus(key: string): Promise<void> {
    const position = this.positionOf(key);
    const outcome = await this.live.refresh(this.projectId(), key);
    if (outcome === 'removed') {
      this.focus.afterRowGone(position);
    } else if (outcome === 'refreshed') {
      this.focus.afterRefreshed(key);
    }
  }

  protected openDeleteDialog(key: string): void {
    this.announcer.clear();
    this.store.clearDeleteError();
    this.deletingKey.set(key);
  }

  protected async confirmDelete(): Promise<void> {
    const key = this.deletingKey();
    if (key === null) {
      return;
    }
    const position = this.positionOf(key);
    const outcome = await this.store.deleteDocument(key);
    if (outcome === 'failed') {
      return;
    }
    this.deletingKey.set(null);
    this.focus.afterRowGone(position);
  }

  protected cancelDelete(): void {
    const key = this.deletingKey();
    this.deletingKey.set(null);
    if (key !== null) {
      this.focus.onRowAction(key, 'delete');
    }
  }

  protected async startPlanning(): Promise<void> {
    await this.planning.startRun();
    if (this.planning.error() === null) {
      await this.router.navigate(['/projects', this.projectId(), 'blueprint']);
    }
  }

  private positionOf(key: string): number {
    return this.rows.rows().findIndex((row) => row.key === key);
  }
}
