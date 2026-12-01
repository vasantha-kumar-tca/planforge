import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  type ElementRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { FitPanel } from '../../../../shared/ui/fit-panel/fit-panel';
import { FileDropZone } from '../../../../shared/ui/file-drop-zone/file-drop-zone';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import { StatusMessage } from '../../../../shared/ui/status-message/status-message';
import { DocumentListComponent } from '../../components/document-list/document-list.component';
import { PasteTextFormComponent } from '../../components/paste-text-form/paste-text-form.component';
import { ProjectFormComponent } from '../../components/project-form/project-form.component';
import { ProjectHeaderComponent } from '../../components/project-header/project-header.component';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { DocumentIntakeStore } from '../../data-access/document-intake.store';
import { DocumentLiveProgressStore } from '../../data-access/document-live-progress.store';
import { isProcessing } from '../../data-access/document-row';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import { ProjectDetailStore } from '../../data-access/project-detail.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import { UploadLeaveGuard } from '../../data-access/upload-leave-guard.store';
import { formatSize } from '../../format-size';
import { type ProjectDraft } from '../../models/project.model';
import { PlanningSectionComponent } from '../planning-section/planning-section.component';
import { ProjectDetailFocus } from './project-detail-focus';

/**
 * The project detail screen. It decides what is shown and which dialog is open; the stores load
 * the project, run uploads and follow progress, `UploadLeaveGuard` decides whether leaving is
 * allowed and `ProjectDetailFocus` decides where focus goes.
 * The stores that belong to one open project are provided here, so uploads and live streams stop
 * when the page is destroyed.
 */
@Component({
  selector: 'rm-project-detail-page',
  imports: [
    ConfirmDialog,
    DocumentListComponent,
    ErrorState,
    FileDropZone,
    FitPanel,
    LoadingState,
    PasteTextFormComponent,
    PlanningSectionComponent,
    ProjectFormComponent,
    ProjectHeaderComponent,
    RouterLink,
    StatusMessage,
  ],
  providers: [
    DocumentRowsStore,
    DocumentLiveProgressStore,
    DocumentIntakeStore,
    ProjectDetailStore,
    UploadLeaveGuard,
    ProjectDetailFocus,
  ],
  templateUrl: './project-detail-page.component.html',
  styleUrl: './project-detail-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    // Files dropped outside the drop zone are ignored, not opened by the browser.
    '(dragover)': '$event.preventDefault()',
    '(drop)': '$event.preventDefault()',
  },
})
export class ProjectDetailPageComponent {
  /** Bound from the route's `:projectId`. */
  readonly projectId = input.required<string>();

  protected readonly store = inject(ProjectDetailStore);
  protected readonly form = inject(ProjectFormStore);
  protected readonly intake = inject(DocumentIntakeStore);
  protected readonly rows = inject(DocumentRowsStore);
  protected readonly announcer = inject(DocumentAnnouncer);
  protected readonly leaveGuard = inject(UploadLeaveGuard);

  protected readonly isEditing = signal(false);
  protected readonly clearPaste = signal(0);
  protected readonly deletingKey = signal<string | null>(null);
  /** The API limits load next to the project; until both are in, the page is not ready. */
  private readonly rulesState = signal<'pending' | 'loaded' | 'failed'>('pending');

  /** The project's own load status, except that a project without its limits is not usable. */
  protected readonly viewStatus = computed(() => {
    const status = this.store.loadStatus();
    if (status !== 'loaded') {
      return status;
    }
    const rules = this.rulesState();
    return rules === 'loaded' ? 'loaded' : rules === 'failed' ? 'failed' : 'loading';
  });
  protected readonly isLoading = computed(
    () => this.viewStatus() === 'idle' || this.viewStatus() === 'loading',
  );
  protected readonly loadingLabel = 'Loading the project…';
  /** The one persistent live region: the loading label, then what the announcer says. */
  protected readonly liveAnnouncement = computed(() =>
    this.isLoading() ? this.loadingLabel : this.announcer.message(),
  );
  /** Planning needs at least one document whose text is ready. */
  protected readonly hasReadyDocuments = computed(() =>
    this.rows.rows().some((row) => row.stage === 'ready'),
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

  private readonly title = inject(Title);
  private readonly live = inject(DocumentLiveProgressStore);
  private readonly focus = inject(ProjectDetailFocus);
  private readonly header = viewChild(ProjectHeaderComponent);
  private readonly notFoundHeading = viewChild<ElementRef<HTMLElement>>('notFoundHeading');
  private readonly dropZone = viewChild(FileDropZone);
  private readonly pasteForm = viewChild(PasteTextFormComponent);
  private readonly documentList = viewChild(DocumentListComponent);

  constructor() {
    this.focus.attach({
      header: this.header,
      notFoundHeading: this.notFoundHeading,
      dropZone: this.dropZone,
      pasteForm: this.pasteForm,
      documentList: this.documentList,
    });
    effect(() => {
      const id = this.projectId();
      untracked(() => {
        void this.loadProject(id);
      });
    });
    effect(() => {
      const name = this.store.project()?.name;
      this.title.setTitle(name === undefined ? 'Project · ReqMapper' : `${name} · ReqMapper`);
    });
    // The announcer outlives this page (it also carries "Created ..." from the list), so empty it.
    inject(DestroyRef).onDestroy(() => {
      this.announcer.clear();
    });
  }

  /** Asked by the route guard; see `UploadLeaveGuard`. */
  canLeave(): boolean | Promise<boolean> {
    return this.leaveGuard.canLeave();
  }

  protected async retryLoad(): Promise<void> {
    await this.loadProject(this.projectId());
  }

  protected openEditForm(): void {
    this.announcer.clear();
    this.form.clearSaveErrors();
    this.isEditing.set(true);
  }

  protected async saveProject(draft: ProjectDraft): Promise<void> {
    const saved = await this.form.updateProject(this.projectId(), draft);
    if (saved !== null) {
      this.store.applySaved(saved);
      this.closeEditForm();
    }
  }

  /** Cancel, Escape, or Close after "no longer exists" (which reloads to show that state). */
  protected async cancelEditForm(): Promise<void> {
    if (this.form.isProjectGone()) {
      this.isEditing.set(false);
      this.form.clearSaveErrors();
      await this.loadProject(this.projectId());
      return;
    }
    this.closeEditForm();
  }

  protected clearFieldError(key: string): void {
    this.form.clearFieldError(key);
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

  protected stayOnPage(): void {
    this.leaveGuard.stay();
  }

  protected leavePage(): void {
    this.leaveGuard.leave();
  }

  /** Loads the project and the API limits together; the page is ready only when both arrived. */
  private async loadProject(projectId: string): Promise<void> {
    this.rulesState.set('pending');
    const [, rulesLoaded] = await Promise.all([this.store.load(projectId), this.ensureRules()]);
    this.rulesState.set(rulesLoaded ? 'loaded' : 'failed');
    this.focus.afterProjectLoaded();
  }

  /** The list page may have loaded the limits already; then they are not asked for again. */
  private ensureRules(): Promise<boolean> {
    return this.form.rules() === null ? this.form.loadRules() : Promise.resolve(true);
  }

  private closeEditForm(): void {
    this.isEditing.set(false);
    this.form.clearSaveErrors();
    this.focus.afterEditClosed();
  }

  private positionOf(key: string): number {
    return this.rows.rows().findIndex((row) => row.key === key);
  }
}
