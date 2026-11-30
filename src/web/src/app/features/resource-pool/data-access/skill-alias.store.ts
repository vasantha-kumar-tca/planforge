import { Injectable, computed, inject, signal } from '@angular/core';
import { type Observable, firstValueFrom, forkJoin } from 'rxjs';
import { type SkillAliasGroup, type SkillAliasGroupRequest } from '../models/skill-alias.model';
import { type DeleteOutcome, type SaveOutcome } from './resource-pool-outcomes';
import { ResourcePoolApiService } from './resource-pool-api.service';
import { ResourcePoolStatusStore } from './resource-pool-status.store';
import {
  type SuggestionAction,
  classifyAliasSaveError,
  classifySuggestError,
  isNotFound,
  staleSuggestionMessage,
  suggestionFailureMessage,
} from './skill-alias-errors';
import {
  aliasDeleteFailedMessage,
  aliasGroupAlreadyDeletedMessage,
  confirmedMessage,
  createdAliasGroupMessage,
  deletedAliasGroupMessage,
  editedAliasGroupMessage,
  editedSuggestionMessage,
  rejectedMessage,
  suggestionsMessage,
} from './skill-alias-messages';
import {
  INITIAL_SKILL_ALIAS_STATE,
  type SkillAliasState,
  type SuggestionActionOutcome,
} from './skill-alias.state';

export type { BusySuggestion, SuggestionActionOutcome } from './skill-alias.state';

/**
 * The skills panel and the alias groups: the server's counts and groups, the suggestion run, and
 * every change to a group. Provided by the feature route. After every change it reloads the counts
 * and the groups, so what is shown is what the server counts; it adds, sorts and decides nothing.
 * Failures become state (card errors, form errors, an alert), never exceptions in templates.
 */
@Injectable()
export class SkillAliasStore {
  private readonly api = inject(ResourcePoolApiService);
  private readonly status = inject(ResourcePoolStatusStore);
  private readonly state = signal<SkillAliasState>(INITIAL_SKILL_ALIAS_STATE);

  /** The server's counts, in the server's order. */
  readonly skills = computed(() => this.state().skills);
  readonly groups = computed(() => this.state().groups);
  /** Groups waiting for review, in the API's order. Rejected groups are never shown. */
  readonly suggestedGroups = computed(() =>
    this.groups().filter((group) => group.status === 'Suggested'),
  );
  readonly loadStatus = computed(() => this.state().loadStatus);
  readonly isSuggesting = computed(() => this.state().isSuggesting);
  readonly suggestFailure = computed(() => this.state().suggestFailure);
  readonly busySuggestion = computed(() => this.state().busySuggestion);
  /** Messages under suggestion cards, by group id. */
  readonly suggestionErrors = computed(() => this.state().suggestionErrors);
  readonly isSaving = computed(() => this.state().isSaving);
  /** The API's `errors` of the last failed save, keyed as the API sends them. */
  readonly fieldErrors = computed(() => this.state().fieldErrors);
  /** A message for a failed save that has no field, or null. */
  readonly formError = computed(() => this.state().formError);
  readonly isGroupGone = computed(() => this.state().isGroupGone);
  readonly isDeleting = computed(() => this.state().isDeleting);
  readonly deleteError = computed(() => this.state().deleteError);
  /** The group the last confirm, create or edit changed, so the page can show its row; else null. */
  readonly lastChangedGroupId = computed(() => this.state().lastChangedGroupId);

  /** First load of the skills section, and Try again: shows the loading state. */
  async loadSkillsAndGroups(): Promise<void> {
    this.patch({ loadStatus: 'loading', suggestFailure: null });
    await this.reloadSkillsAndGroups();
  }

  /**
   * Reloads the counts and the groups without a loading state, so the rows stay on screen until the
   * server's answer replaces them. Failing leaves the section in its error state.
   */
  async reloadSkillsAndGroups(): Promise<void> {
    try {
      const [response, groups] = await firstValueFrom(
        forkJoin([this.api.getPoolSkills(), this.api.listAliasGroups()]),
      );
      this.patch({ skills: response.skills, groups, loadStatus: 'loaded', suggestionErrors: {} });
    } catch {
      this.patch({ loadStatus: 'failed' });
    }
  }

  /** Asks the assistant for suggestions. Existing suggestions stay; counts do not change. */
  async suggestAliases(): Promise<void> {
    if (this.isSuggesting()) {
      return;
    }
    this.status.clear();
    this.patch({ isSuggesting: true, suggestFailure: null });
    try {
      const response = await firstValueFrom(this.api.suggestAliases());
      this.patch({ isSuggesting: false });
      this.status.show(suggestionsMessage(response));
      await this.reloadSkillsAndGroups();
    } catch (error: unknown) {
      this.patch({ isSuggesting: false, suggestFailure: classifySuggestError(error) });
    }
  }

  confirmGroup(id: string): Promise<SuggestionActionOutcome> {
    return this.actOnSuggestion(id, 'confirm');
  }

  rejectGroup(id: string): Promise<SuggestionActionOutcome> {
    return this.actOnSuggestion(id, 'reject');
  }

  /** Creates a group that counts at once (the API confirms it). */
  createGroup(request: SkillAliasGroupRequest): Promise<SaveOutcome> {
    return this.saveGroup(this.api.createAliasGroup(request), (group) =>
      createdAliasGroupMessage(group.canonicalName),
    );
  }

  /** Saves an edit. A suggestion stays a suggestion; confirming it is a separate step. */
  updateGroup(id: string, request: SkillAliasGroupRequest): Promise<SaveOutcome> {
    const wasSuggested = this.suggestedGroups().some((group) => group.id === id);
    return this.saveGroup(this.api.updateAliasGroup(id, request), (group) =>
      wasSuggested
        ? editedSuggestionMessage(group.canonicalName)
        : editedAliasGroupMessage(group.canonicalName),
    );
  }

  /** Deletes a confirmed group. When the API says it is already gone (404) the lists reload. */
  async deleteGroup(id: string): Promise<DeleteOutcome> {
    const group = this.groups().find((candidate) => candidate.id === id);
    if (group === undefined) {
      return 'alreadyGone';
    }
    this.status.clear();
    this.patch({ isDeleting: true, deleteError: null });
    try {
      await firstValueFrom(this.api.deleteAliasGroup(id));
      this.status.show(deletedAliasGroupMessage(group.canonicalName));
      await this.reloadSkillsAndGroups();
      this.patch({ isDeleting: false });
      return 'deleted';
    } catch (error: unknown) {
      if (isNotFound(error)) {
        this.status.show(aliasGroupAlreadyDeletedMessage(group.canonicalName));
        await this.reloadSkillsAndGroups();
        this.patch({ isDeleting: false });
        return 'alreadyGone';
      }
      this.patch({
        isDeleting: false,
        deleteError: aliasDeleteFailedMessage(group.canonicalName),
      });
      return 'failed';
    }
  }

  /** Forgets the errors of the last save, for example when the form opens or closes. */
  clearFormErrors(): void {
    this.patch({ fieldErrors: {}, formError: null, isGroupGone: false });
  }

  /** Forgets the API's error for one form field, because the user changed that field. */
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

  clearSuggestFailure(): void {
    this.patch({ suggestFailure: null });
  }

  private async actOnSuggestion(
    id: string,
    action: SuggestionAction,
  ): Promise<SuggestionActionOutcome> {
    if (this.busySuggestion() !== null) {
      return 'failed';
    }
    const group = this.suggestedGroups().find((candidate) => candidate.id === id);
    if (group === undefined) {
      return 'alreadyHandled';
    }
    this.status.clear();
    this.patch({
      busySuggestion: { groupId: id, action },
      suggestionErrors: this.withoutSuggestionError(id),
    });
    try {
      const result = await firstValueFrom(
        action === 'confirm' ? this.api.confirmAliasGroup(id) : this.api.rejectAliasGroup(id),
      );
      this.patch({
        busySuggestion: null,
        lastChangedGroupId: action === 'confirm' ? result.id : null,
      });
      this.status.show(
        action === 'confirm'
          ? confirmedMessage(result.canonicalName)
          : rejectedMessage(result.canonicalName),
      );
      await this.reloadSkillsAndGroups();
      return 'done';
    } catch (error: unknown) {
      this.patch({ busySuggestion: null });
      const stale = staleSuggestionMessage(error);
      if (stale !== null) {
        this.status.show(stale);
        await this.reloadSkillsAndGroups();
        return 'alreadyHandled';
      }
      this.patch({
        suggestionErrors: {
          ...this.suggestionErrors(),
          [id]: suggestionFailureMessage(error, action, group.canonicalName),
        },
      });
      return 'failed';
    }
  }

  private async saveGroup(
    request: Observable<SkillAliasGroup>,
    successMessage: (group: SkillAliasGroup) => string,
  ): Promise<SaveOutcome> {
    this.status.clear();
    this.patch({
      isSaving: true,
      fieldErrors: {},
      formError: null,
      isGroupGone: false,
      lastChangedGroupId: null,
    });
    try {
      const group = await firstValueFrom(request);
      this.patch({ lastChangedGroupId: group.id });
      this.status.show(successMessage(group));
      await this.reloadSkillsAndGroups();
      this.patch({ isSaving: false });
      return 'saved';
    } catch (error: unknown) {
      const { fieldErrors, message, isGone } = classifyAliasSaveError(error);
      this.patch({ isSaving: false, fieldErrors, formError: message, isGroupGone: isGone });
      return 'notSaved';
    }
  }

  private withoutSuggestionError(id: string): Readonly<Record<string, string>> {
    return Object.fromEntries(
      Object.entries(this.suggestionErrors()).filter(([groupId]) => groupId !== id),
    );
  }

  private patch(change: Partial<SkillAliasState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}
