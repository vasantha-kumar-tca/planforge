import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ToastService } from '../../../core/toast/toast.service';
import { type ProjectDetail, type ProjectSummary } from '../models/project.model';
import { isNotFound } from './project-errors';
import { ProjectsApiService } from './projects-api.service';
import {
  projectAlreadyDeletedMessage,
  projectDeleteFailedMessage,
  projectDeletedMessage,
  projectSavedMessage,
} from './projects-messages';
import { type DeleteOutcome, type LoadStatus } from './projects-outcomes';

interface ProjectsState {
  readonly projects: readonly ProjectSummary[];
  readonly loadStatus: LoadStatus;
  readonly isDeleting: boolean;
  readonly deleteError: string | null;
  readonly statusMessage: string | null;
}

const INITIAL_STATE: ProjectsState = {
  projects: [],
  loadStatus: 'idle',
  isDeleting: false,
  deleteError: null,
  statusMessage: null,
};

/**
 * The Projects list screen's state. Provided by the feature route. The list keeps the API's order;
 * an edited project stays in place, so the client holds no copy of the server's ordering rule.
 */
@Injectable()
export class ProjectsStore {
  private readonly api = inject(ProjectsApiService);
  private readonly toast = inject(ToastService);
  private readonly state = signal<ProjectsState>(INITIAL_STATE);

  readonly projects = computed(() => this.state().projects);
  readonly projectCount = computed(() => this.projects().length);
  readonly loadStatus = computed(() => this.state().loadStatus);
  readonly isDeleting = computed(() => this.state().isDeleting);
  readonly deleteError = computed(() => this.state().deleteError);
  readonly statusMessage = computed(() => this.state().statusMessage);

  async loadProjects(): Promise<void> {
    this.patch({ loadStatus: 'loading', statusMessage: null });
    try {
      this.patch({ projects: await firstValueFrom(this.api.listProjects()), loadStatus: 'loaded' });
    } catch {
      this.patch({ loadStatus: 'failed' });
    }
  }

  /** Shows a project the person just saved in the dialog, without reloading the list. */
  applySaved(saved: ProjectDetail): void {
    this.patch({
      projects: this.projects().map((project) =>
        project.id === saved.id
          ? {
              ...project,
              name: saved.name,
              durationWeeks: saved.durationWeeks,
              documentCount: saved.documents.length,
              updatedAt: saved.updatedAt,
            }
          : project,
      ),
    });
    this.showOutcome(projectSavedMessage(saved.name));
  }

  /** When the API says the project is already gone (404) the list is reloaded to show the truth. */
  async deleteProject(id: string): Promise<DeleteOutcome> {
    const project = this.projects().find((candidate) => candidate.id === id);
    if (project === undefined) {
      return 'alreadyGone';
    }
    this.patch({ isDeleting: true, deleteError: null });
    try {
      await firstValueFrom(this.api.deleteProject(id));
      this.patch({
        projects: this.projects().filter((candidate) => candidate.id !== id),
        isDeleting: false,
      });
      this.showOutcome(projectDeletedMessage(project.name));
      return 'deleted';
    } catch (error: unknown) {
      if (isNotFound(error)) {
        this.patch({ isDeleting: false });
        await this.loadProjects();
        this.showOutcome(projectAlreadyDeletedMessage(project.name));
        return 'alreadyGone';
      }
      this.patch({ isDeleting: false, deleteError: projectDeleteFailedMessage(project.name) });
      return 'failed';
    }
  }

  clearDeleteError(): void {
    this.patch({ deleteError: null });
  }

  clearStatusMessage(): void {
    this.patch({ statusMessage: null });
  }

  /** Keeps the outcome for the page's status region and floats it as a toast. */
  private showOutcome(text: string): void {
    this.patch({ statusMessage: text });
    this.toast.show(text);
  }

  private patch(change: Partial<ProjectsState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}
