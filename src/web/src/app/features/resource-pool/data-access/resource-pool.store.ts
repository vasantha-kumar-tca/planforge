import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, forkJoin } from 'rxjs';
import { isValidationProblem, problemFromError } from '../../../core/http/problem-details';
import { type FieldErrors } from './models/field-errors.model';
import {
  type AddTeamMemberRequest,
  type TeamMember,
  type UpdateTeamMemberRequest,
} from './models/team-member.model';
import { type TeamMemberRules } from './models/team-member-rules.model';
import {
  SAVE_UNREACHABLE_MESSAGE,
  SAVE_UNREADABLE_MESSAGE,
  addedMessage,
  alreadyRemovedMessage,
  deleteFailedMessage,
  deletedMessage,
  savedMessage,
} from './resource-pool-messages';
import { ResourcePoolApiService } from './resource-pool-api.service';
import { type DeleteOutcome, type LoadStatus, type SaveOutcome } from './resource-pool-outcomes';
import { ResourcePoolStatusStore } from './resource-pool-status.store';

/** Why a save did not happen when the API gave no field errors. */
type SaveFailure = 'unreadable' | 'unreachable' | 'memberGone';

interface ResourcePoolState {
  readonly members: readonly TeamMember[];
  readonly rules: TeamMemberRules | null;
  readonly loadStatus: LoadStatus;
  readonly isSaving: boolean;
  readonly fieldErrors: FieldErrors;
  readonly saveFailure: SaveFailure | null;
  readonly isDeleting: boolean;
  readonly deleteError: string | null;
}

const INITIAL_STATE: ResourcePoolState = {
  members: [],
  rules: null,
  loadStatus: 'idle',
  isSaving: false,
  fieldErrors: {},
  saveFailure: null,
  isDeleting: false,
  deleteError: null,
};

interface SaveError {
  readonly fieldErrors: FieldErrors;
  readonly failure: SaveFailure | null;
}

/**
 * Sorts a failed save into what the form can show: the API's field errors (a 400 with `errors`),
 * a deleted member (404, only an edit can meet it), or a message for everything else.
 */
function classifySaveError(error: unknown): SaveError {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      return { fieldErrors: {}, failure: 'memberGone' };
    }
    if (error.status === 400) {
      const problem = problemFromError(error);
      if (isValidationProblem(problem) && Object.keys(problem.errors).length > 0) {
        return { fieldErrors: problem.errors, failure: null };
      }
      return { fieldErrors: {}, failure: 'unreadable' };
    }
  }
  return { fieldErrors: {}, failure: 'unreachable' };
}

function isNotFound(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 404;
}

/**
 * The Resource Pool screen's state. Provided by the feature route, so it lives and dies with the
 * screen. Signals are read-only; the methods are what the user can do. Failures become state
 * (field errors, a form message), never exceptions in templates.
 *
 * The list keeps the API's order on load; a new member is appended and an edited member stays in
 * place (plan D12), so the client holds no copy of the server's ordering rule.
 */
@Injectable()
export class ResourcePoolStore {
  private readonly api = inject(ResourcePoolApiService);
  private readonly status = inject(ResourcePoolStatusStore);
  private readonly state = signal<ResourcePoolState>(INITIAL_STATE);

  readonly members = computed(() => this.state().members);
  readonly memberCount = computed(() => this.members().length);
  /** The API's limits; null until the first successful load. */
  readonly rules = computed(() => this.state().rules);
  readonly loadStatus = computed(() => this.state().loadStatus);
  readonly isSaving = computed(() => this.state().isSaving);
  /** The API's `errors` of the last failed save, keyed as the API sends them. */
  readonly fieldErrors = computed(() => this.state().fieldErrors);
  readonly isMemberGone = computed(() => this.state().saveFailure === 'memberGone');
  /** A message for a failed save that has no field errors, or null. */
  readonly formError = computed(() => {
    const failure = this.state().saveFailure;
    if (failure === 'unreadable') {
      return SAVE_UNREADABLE_MESSAGE;
    }
    return failure === 'unreachable' ? SAVE_UNREACHABLE_MESSAGE : null;
  });
  readonly isDeleting = computed(() => this.state().isDeleting);
  readonly deleteError = computed(() => this.state().deleteError);
  readonly statusMessage = this.status.message;

  /** Loads the members and the rules together; the screen needs both. */
  async loadPool(): Promise<void> {
    this.status.clear();
    this.patch({ loadStatus: 'loading' });
    try {
      const [members, rules] = await firstValueFrom(
        forkJoin([this.api.listMembers(), this.api.getRules()]),
      );
      this.patch({ members, rules, loadStatus: 'loaded' });
    } catch {
      this.patch({ loadStatus: 'failed' });
    }
  }

  async addMember(request: AddTeamMemberRequest): Promise<SaveOutcome> {
    this.beginSave();
    try {
      const created = await firstValueFrom(this.api.addMember(request));
      this.patch({ members: [...this.members(), created] });
      this.status.show(addedMessage(created.name));
      this.patch({ isSaving: false });
      return 'saved';
    } catch (error: unknown) {
      this.failSave(error);
      return 'notSaved';
    }
  }

  async updateMember(id: string, request: UpdateTeamMemberRequest): Promise<SaveOutcome> {
    this.beginSave();
    try {
      const updated = await firstValueFrom(this.api.updateMember(id, request));
      this.patch({
        members: this.members().map((member) => (member.id === id ? updated : member)),
      });
      this.status.show(savedMessage(updated.name));
      this.patch({ isSaving: false });
      return 'saved';
    } catch (error: unknown) {
      this.failSave(error);
      return 'notSaved';
    }
  }

  /**
   * Removes a member. When the API says the member is already gone (404) the pool is reloaded, so
   * the list shows the truth, and the outcome is `alreadyGone`.
   */
  async deleteMember(id: string): Promise<DeleteOutcome> {
    const member = this.members().find((candidate) => candidate.id === id);
    if (member === undefined) {
      return 'alreadyGone';
    }
    this.patch({ isDeleting: true, deleteError: null });
    try {
      await firstValueFrom(this.api.deleteMember(id));
      this.patch({ members: this.members().filter((candidate) => candidate.id !== id) });
      this.status.show(deletedMessage(member.name));
      this.patch({ isDeleting: false });
      return 'deleted';
    } catch (error: unknown) {
      if (isNotFound(error)) {
        await this.reloadAfterAlreadyRemoved(member.name);
        return 'alreadyGone';
      }
      this.patch({ isDeleting: false, deleteError: deleteFailedMessage(member.name) });
      return 'failed';
    }
  }

  /** A team was renamed: the members in it carry the new name. */
  reflectTeamRenamed(teamId: string, name: string): void {
    this.patch({
      members: this.members().map((member) =>
        member.teamId === teamId ? { ...member, teamName: name } : member,
      ),
    });
  }

  /** A team was deleted: its members have no team. */
  reflectTeamDeleted(teamId: string): void {
    this.patch({
      members: this.members().map((member) =>
        member.teamId === teamId ? { ...member, teamId: null, teamName: null } : member,
      ),
    });
  }

  /** A team's members were set: the listed members are in it, its other former members are not. */
  reflectTeamMembers(teamId: string, teamName: string, memberIds: readonly string[]): void {
    this.patch({
      members: this.members().map((member) => {
        if (memberIds.includes(member.id)) {
          return { ...member, teamId, teamName };
        }
        return member.teamId === teamId ? { ...member, teamId: null, teamName: null } : member;
      }),
    });
  }

  /** Forgets the errors of the last save, for example when a form opens or closes. */
  clearSaveErrors(): void {
    this.patch({ fieldErrors: {}, saveFailure: null });
  }

  /** Forgets the API's error for one field, because the user changed that field. */
  clearFieldError(key: string): void {
    if (!(key in this.fieldErrors())) {
      return;
    }
    const remaining = Object.fromEntries(
      Object.entries(this.fieldErrors()).filter(([errorKey]) => errorKey !== key),
    );
    this.patch({ fieldErrors: remaining });
  }

  clearDeleteError(): void {
    this.patch({ deleteError: null });
  }

  clearStatusMessage(): void {
    this.status.clear();
  }

  private async reloadAfterAlreadyRemoved(name: string): Promise<void> {
    this.patch({ isDeleting: false });
    await this.loadPool();
    if (this.loadStatus() === 'loaded') {
      this.status.show(alreadyRemovedMessage(name));
    }
  }

  private beginSave(): void {
    this.patch({ isSaving: true, fieldErrors: {}, saveFailure: null });
  }

  private failSave(error: unknown): void {
    const { fieldErrors, failure } = classifySaveError(error);
    this.patch({ isSaving: false, fieldErrors, saveFailure: failure });
  }

  private patch(change: Partial<ResourcePoolState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}
