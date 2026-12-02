import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  type OnInit,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Router } from '@angular/router';
import { formatCount } from '../../../../shared/format/format-count';
import { Button } from '../../../../shared/ui/button/button';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { SkeletonRows } from '../../../../shared/ui/skeleton-rows/skeleton-rows';
import { StatusMessage } from '../../../../shared/ui/status-message/status-message';
import { SummaryLine } from '../../../../shared/ui/summary-line/summary-line';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import { ProjectFormComponent } from '../../components/project-form/project-form.component';
import { ProjectTableComponent } from '../../components/project-table/project-table.component';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import { ProjectsStore } from '../../data-access/projects.store';
import { projectCreatedMessage } from '../../data-access/projects-messages';
import { type ProjectDraft, type ProjectSummary } from '../../models/project.model';

/** The open create or edit dialog: `project` is the one being edited, null when creating. */
interface FormTarget {
  readonly project: ProjectSummary | null;
}

function deleteMessageOf(project: ProjectSummary | null): string {
  const count = project?.documentCount ?? 0;
  if (count === 0) {
    return 'The project will be removed. This cannot be undone.';
  }
  return count === 1
    ? 'The project and its requirements document, including its uploaded file, will be removed. A document still being processed stops. This cannot be undone.'
    : `The project and its ${String(count)} requirements documents, including their uploaded files, will be removed. Documents still being processed stop. This cannot be undone.`;
}

/**
 * The Projects screen. It decides what is shown (loading, error, empty, table), which dialog is
 * open and where focus goes when one closes; the stores do the work and the components only show
 * things and report what the user asked for.
 */
@Component({
  selector: 'rm-projects-page',
  imports: [
    Button,
    ConfirmDialog,
    EmptyState,
    ErrorState,
    ProjectFormComponent,
    ProjectTableComponent,
    SkeletonRows,
    StatusMessage,
    SummaryLine,
    ViewLayout,
  ],
  templateUrl: './projects-page.component.html',
  styleUrl: './projects-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectsPageComponent implements OnInit {
  protected readonly store = inject(ProjectsStore);
  protected readonly form = inject(ProjectFormStore);

  protected readonly formTarget = signal<FormTarget | null>(null);
  protected readonly deleting = signal<ProjectSummary | null>(null);

  protected readonly isLoading = computed(
    () => this.store.loadStatus() === 'idle' || this.store.loadStatus() === 'loading',
  );
  protected readonly isPopulated = computed(
    () => this.store.loadStatus() === 'loaded' && this.store.projectCount() > 0,
  );
  protected readonly countLabel = computed(() => {
    return formatCount(this.store.projectCount(), 'project', 'projects');
  });
  /** The project whose form is open, so its table row stays highlighted. */
  protected readonly editedProjectId = computed(() => this.formTarget()?.project?.id ?? null);
  protected readonly isDeleteOpen = computed(() => this.deleting() !== null);
  protected readonly deleteHeading = computed(() => `Delete ${this.deleting()?.name ?? ''}?`);
  protected readonly deleteMessage = computed(() => deleteMessageOf(this.deleting()));

  private readonly router = inject(Router);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly injector = inject(Injector);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly headerCreateButton = viewChild<string, ElementRef<HTMLElement>>('headerCreate', {
    read: ElementRef,
  });
  private readonly emptyCreateButton = viewChild<string, ElementRef<HTMLElement>>('emptyCreate', {
    read: ElementRef,
  });
  private readonly list = viewChild(ProjectTableComponent);

  ngOnInit(): void {
    void this.form.loadRules();
    void this.store.loadProjects();
  }

  protected async retryLoad(): Promise<void> {
    await this.store.loadProjects();
    this.focusAfterRender(() => {
      this.focusHeading();
    });
  }

  protected openCreateForm(): void {
    this.openForm({ project: null });
  }

  protected openEditForm(projectId: string): void {
    const project = this.store.projects().find((candidate) => candidate.id === projectId);
    if (project !== undefined) {
      this.openForm({ project });
    }
  }

  protected async saveProject(draft: ProjectDraft): Promise<void> {
    const target = this.formTarget();
    if (target === null) {
      return;
    }
    if (target.project === null) {
      await this.createProject(draft);
      return;
    }
    const saved = await this.form.updateProject(target.project.id, draft);
    if (saved !== null) {
      this.store.applySaved(saved);
      this.closeForm(target);
    }
  }

  /** Cancel, Escape, or Close after "no longer exists" (which also reloads the list). */
  protected async cancelForm(): Promise<void> {
    const target = this.formTarget();
    if (target === null) {
      return;
    }
    if (this.form.isProjectGone()) {
      this.closeForm(null);
      await this.store.loadProjects();
      this.focusAfterRender(() => {
        this.focusHeading();
      });
      return;
    }
    this.closeForm(target);
  }

  protected clearFieldError(key: string): void {
    this.form.clearFieldError(key);
  }

  protected openDeleteDialog(projectId: string): void {
    const project = this.store.projects().find((candidate) => candidate.id === projectId);
    if (project === undefined) {
      return;
    }
    this.store.clearStatusMessage();
    this.store.clearDeleteError();
    this.deleting.set(project);
  }

  protected async confirmDelete(): Promise<void> {
    const project = this.deleting();
    if (project === null) {
      return;
    }
    const position = this.store.projects().findIndex((candidate) => candidate.id === project.id);
    const outcome = await this.store.deleteProject(project.id);
    if (outcome === 'failed') {
      return;
    }
    this.deleting.set(null);
    this.focusAfterRender(() => {
      if (outcome === 'deleted') {
        this.focusAfterDelete(position);
      } else {
        this.focusHeading();
      }
    });
  }

  protected cancelDelete(): void {
    const project = this.deleting();
    this.deleting.set(null);
    if (project !== null) {
      this.focusAfterRender(() => {
        this.list()?.focusAction(project.id, 'delete');
      });
    }
  }

  /** A created project opens its own page, which announces that it was created. */
  private async createProject(draft: ProjectDraft): Promise<void> {
    const created = await this.form.createProject(draft);
    if (created === null) {
      return;
    }
    this.formTarget.set(null);
    this.form.clearSaveErrors();
    this.announcer.announce(projectCreatedMessage(created.name), 'success');
    await this.router.navigate(['/projects', created.id]);
  }

  private openForm(target: FormTarget): void {
    this.store.clearStatusMessage();
    this.form.clearSaveErrors();
    this.formTarget.set(target);
  }

  /** Closes the form and returns focus to what opened it; `null` skips the focus (the list reloads). */
  private closeForm(target: FormTarget | null): void {
    this.formTarget.set(null);
    this.form.clearSaveErrors();
    if (target === null) {
      return;
    }
    const projectId = target.project?.id;
    this.focusAfterRender(() => {
      if (projectId === undefined) {
        this.focusCreateButton();
      } else {
        this.list()?.focusAction(projectId, 'edit');
      }
    });
  }

  /** After a delete, focus goes to the name link of the row now in that position, else the one before. */
  private focusAfterDelete(position: number): void {
    const remaining = this.store.projects();
    const next = remaining.at(position) ?? remaining.at(position - 1);
    if (next === undefined) {
      this.focusCreateButton();
    } else {
      this.list()?.focusAction(next.id, 'open');
    }
  }

  private focusCreateButton(): void {
    (this.headerCreateButton() ?? this.emptyCreateButton())?.nativeElement.focus();
  }

  private focusHeading(): void {
    this.heading()?.nativeElement.focus();
  }

  private focusAfterRender(focus: () => void): void {
    afterNextRender(focus, { injector: this.injector });
  }
}
