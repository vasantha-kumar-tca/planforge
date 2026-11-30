import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, type Observable } from 'rxjs';
import { type ProjectDetail, type ProjectDraft, type ProjectRules } from '../models/project.model';
import { classifySaveError, type FieldErrors, type SaveFailure } from './project-errors';
import { ProjectsApiService } from './projects-api.service';
import {
  PROJECT_SAVE_UNREACHABLE_MESSAGE,
  PROJECT_SAVE_UNREADABLE_MESSAGE,
} from './projects-messages';

interface ProjectFormState {
  readonly rules: ProjectRules | null;
  readonly isSaving: boolean;
  readonly fieldErrors: FieldErrors;
  readonly saveFailure: SaveFailure | null;
}

const INITIAL_STATE: ProjectFormState = {
  rules: null,
  isSaving: false,
  fieldErrors: {},
  saveFailure: null,
};

/**
 * What the create and edit dialog needs on both project screens: the API's limits, and the
 * outcome of the last save as state (field errors or a message), never as an exception. Provided
 * by the feature route so the list and the detail page share one instance.
 */
@Injectable()
export class ProjectFormStore {
  private readonly api = inject(ProjectsApiService);
  private readonly state = signal<ProjectFormState>(INITIAL_STATE);

  /** The API's limits; null until loaded. Without them hints are left out and nothing is pre-checked. */
  readonly rules = computed(() => this.state().rules);
  readonly isSaving = computed(() => this.state().isSaving);
  /** The API's `errors` of the last failed save, keyed as the API sends them. */
  readonly fieldErrors = computed(() => this.state().fieldErrors);
  readonly isProjectGone = computed(() => this.state().saveFailure === 'projectGone');
  /** A message for a failed save that has no field errors, or null. */
  readonly formError = computed(() => {
    const failure = this.state().saveFailure;
    if (failure === 'unreadable') {
      return PROJECT_SAVE_UNREADABLE_MESSAGE;
    }
    return failure === 'unreachable' ? PROJECT_SAVE_UNREACHABLE_MESSAGE : null;
  });

  /**
   * Loads the limits and says whether that worked. The list page ignores a failure (the dialog
   * works without limits); the detail page treats it as a failed load, because its file picker
   * needs them.
   */
  async loadRules(): Promise<boolean> {
    try {
      this.patch({ rules: await firstValueFrom(this.api.getRules()) });
      return true;
    } catch {
      this.patch({ rules: null });
      return false;
    }
  }

  /** Returns the created project, or null when the save failed (the state says why). */
  createProject(draft: ProjectDraft): Promise<ProjectDetail | null> {
    return this.save(this.api.createProject(draft));
  }

  /** Returns the saved project, or null when the save failed (the state says why). */
  updateProject(id: string, draft: ProjectDraft): Promise<ProjectDetail | null> {
    return this.save(this.api.updateProject(id, draft));
  }

  /** Forgets the errors of the last save, for example when a dialog opens or closes. */
  clearSaveErrors(): void {
    this.patch({ fieldErrors: {}, saveFailure: null });
  }

  /** Forgets the API's error for one field, because the user changed that field. */
  clearFieldError(key: string): void {
    if (!(key in this.fieldErrors())) {
      return;
    }
    this.patch({
      fieldErrors: Object.fromEntries(
        Object.entries(this.fieldErrors()).filter(([errorKey]) => errorKey !== key),
      ),
    });
  }

  private async save(request: Observable<ProjectDetail>): Promise<ProjectDetail | null> {
    this.patch({ isSaving: true, fieldErrors: {}, saveFailure: null });
    try {
      const saved = await firstValueFrom(request);
      this.patch({ isSaving: false });
      return saved;
    } catch (error: unknown) {
      const { fieldErrors, failure } = classifySaveError(error);
      this.patch({ isSaving: false, fieldErrors, saveFailure: failure });
      return null;
    }
  }

  private patch(change: Partial<ProjectFormState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}
