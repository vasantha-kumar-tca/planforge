import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { formatCount } from '../../../../shared/format/format-count';
import { ActionBar } from '../../../../shared/ui/action-bar/action-bar';
import { Button } from '../../../../shared/ui/button/button';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { FileDropZone } from '../../../../shared/ui/file-drop-zone/file-drop-zone';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import { ClarificationPanelComponent } from '../../components/clarification-panel/clarification-panel.component';
import { DocumentListComponent } from '../../components/document-list/document-list.component';
import { PlanningRunPanelComponent } from '../../components/planning-run-panel/planning-run-panel.component';
import { PlanningScopeDialogComponent } from '../../components/planning-scope-dialog/planning-scope-dialog.component';
import { PasteTextFormComponent } from '../../components/paste-text-form/paste-text-form.component';
import { DocumentsSummaryComponent } from '../../components/documents-summary/documents-summary.component';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { DocumentIntakeStore } from '../../data-access/document-intake.store';
import { DocumentLiveProgressStore } from '../../data-access/document-live-progress.store';
import { isProcessing } from '../../data-access/document-row';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import { PLANNING_LOAD_FAILED_MESSAGE } from '../../data-access/planning-messages';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanningScopeStore } from '../../data-access/planning-scope.store';
import { ProjectDetailStore } from '../../data-access/project-detail.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import { type StartPlanningRunRequest } from '../../models/planning.model';
import { formatSize } from '../../format-size';
import { type ProjectTabPage } from '../../project-tab-page';
import { DocumentPreviewStore } from '../../data-access/document-preview.store';
import { ProjectFocus } from '../../project-focus';
import { blueprintPhaseOf } from '../../blueprint-phase';
import { isPlanInProgress } from '../../plan-progress';
import { currentStepOf } from '../../project-steps';

/** What the action bar offers: start planning, or the link to the step that holds the work now. */
type ActionBarKind = 'start' | 'review-blueprint' | 'open-blueprint' | 'open-plan' | 'none';

/**
 * The Requirements step: the documents of the project, the ways to add more, and the action bar
 * that starts planning. It also shows the run until it has a blueprint to review (progress, or a
 * failure with Retry); then the step navigation offers the Blueprint. The project itself is loaded
 * by the frame, so this step has no loading or failed state of its own for the documents.
 */
@Component({
  selector: 'rm-documents-tab-page',
  imports: [
    ActionBar,
    Button,
    ClarificationPanelComponent,
    ConfirmDialog,
    DocumentListComponent,
    DocumentsSummaryComponent,
    EmptyState,
    FileDropZone,
    PasteTextFormComponent,
    PlanningRunPanelComponent,
    PlanningScopeDialogComponent,
    RouterLink,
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
  protected readonly scope = inject(PlanningScopeStore);
  private readonly plan = inject(PlanStore);
  private readonly preview = inject(DocumentPreviewStore);

  protected readonly clearPaste = signal(0);
  protected readonly deletingKey = signal<string | null>(null);
  protected readonly isScopeDialogOpen = signal(false);

  /** Planning needs at least one document whose text is ready. */
  protected readonly hasReadyDocuments = computed(() =>
    this.rows.rows().some((row) => row.stage === 'ready'),
  );
  /** The run ended because the documents do not describe something to build; its questions show above the list. */
  protected readonly clarification = computed(() => {
    const run = this.planning.run();
    return run?.status === 'NeedsClarification' ? run.clarification : null;
  });
  /** A run that has no blueprint yet (running, or failed before it): its progress shows here. */
  protected readonly runBeforeBlueprint = computed(() => {
    const run = this.planning.run();
    const before = run !== null && blueprintPhaseOf(run) === null && !isPlanInProgress(run);
    return before && (run.status === 'Running' || run.status === 'Failed') ? run : null;
  });
  protected readonly actionBarKind = computed<ActionBarKind>(() => {
    const run = this.planning.run();
    switch (currentStepOf(run, this.plan.plan() !== null)) {
      case 'documents':
        return run === null || run.status === 'NeedsClarification' ? 'start' : 'none';
      case 'blueprint':
        return run?.status === 'AwaitingBlueprintReview' ? 'review-blueprint' : 'open-blueprint';
      case 'plan':
        return 'open-plan';
    }
  });
  protected readonly isEmpty = computed(() => this.rows.rows().length === 0);
  protected readonly readyCount = computed(
    () => this.rows.rows().filter((row) => row.stage === 'ready').length,
  );
  protected readonly startNote = computed(() =>
    this.hasReadyDocuments()
      ? `${formatCount(this.readyCount(), 'document', 'documents')} ready`
      : 'Planning needs at least one ready document.',
  );
  /** The start error, or the failed read of the latest run; both are shown in the alert slot. */
  protected readonly errorText = computed(() =>
    this.planning.loadStatus() === 'failed' ? PLANNING_LOAD_FAILED_MESSAGE : this.planning.error(),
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
  private readonly injector = inject(Injector);
  private readonly dropZone = viewChild(FileDropZone);
  private readonly runPanel = viewChild(PlanningRunPanelComponent);
  private readonly pasteForm = viewChild(PasteTextFormComponent);
  private readonly documentList = viewChild(DocumentListComponent);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly startButton = viewChild<string, ElementRef<HTMLElement>>('startButton', {
    read: ElementRef,
  });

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

  protected openPreview(key: string): void {
    const row = this.rows.find(key);
    if (row === undefined || row.documentId === null) {
      return;
    }
    void this.preview.open({
      projectId: this.projectId(),
      documentId: row.documentId,
      fileName: row.fileName,
    });
  }

  focusHeading(): void {
    this.heading().nativeElement.focus();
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

  protected async refreshDocument(key: string): Promise<void> {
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

  protected async retryRun(): Promise<void> {
    await this.planning.retry();
    if (this.planning.error() === null) {
      this.focusRunPanel();
    }
  }

  protected refreshRun(): void {
    void this.planning.refreshStatus();
  }

  protected async retryPlanningLoad(): Promise<void> {
    await this.planning.loadLatest(this.projectId());
  }

  /** Start planning asks for the scope first; the run starts from the dialog. */
  protected openScopeDialog(): void {
    this.planning.dismissError();
    this.isScopeDialogOpen.set(true);
    void this.scope.loadTeams();
  }

  protected closeScopeDialog(): void {
    this.isScopeDialogOpen.set(false);
    this.planning.dismissError();
    afterNextRender(() => this.startButton()?.nativeElement.focus(), { injector: this.injector });
  }

  protected async startPlanning(request: StartPlanningRunRequest): Promise<void> {
    await this.planning.startRun(request);
    if (this.planning.error() === null) {
      this.isScopeDialogOpen.set(false);
      this.focusRunPanel();
    } else if (!this.planning.startErrorInDialog()) {
      this.isScopeDialogOpen.set(false);
    }
  }

  /** The run panel is drawn after the run arrives, so focus waits for the next render. */
  private focusRunPanel(): void {
    afterNextRender(() => this.runPanel()?.focusHeading(), { injector: this.injector });
  }

  private positionOf(key: string): number {
    return this.rows.rows().findIndex((row) => row.key === key);
  }
}
