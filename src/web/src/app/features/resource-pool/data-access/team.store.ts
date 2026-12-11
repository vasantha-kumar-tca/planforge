import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { isValidationProblem, problemFromError } from '../../../core/http/problem-details';
import { type FieldErrors } from './models/field-errors.model';
import { type Team } from './models/team.model';
import { type TeamMember } from './models/team-member.model';
import {
  SAVE_UNREADABLE_MESSAGE,
  TEAM_SAVE_UNREACHABLE_MESSAGE,
  deleteFailedMessage,
  filteredMessage,
  teamCreatedMessage,
  teamDeletedMessage,
  teamMembersSavedMessage,
  teamRenamedMessage,
  unfilteredMessage,
} from './resource-pool-messages';
import { ResourcePoolApiService } from './resource-pool-api.service';
import { type DeleteOutcome, type LoadStatus, type SaveOutcome } from './resource-pool-outcomes';
import { ResourcePoolStatusStore } from './resource-pool-status.store';
import { ResourcePoolStore } from './resource-pool.store';

/** The team filter: `ALL_TEAMS`, `NO_TEAM` (members without a team) or one team's id. */
export type TeamFilter = string;

export const ALL_TEAMS: TeamFilter = 'all';
export const NO_TEAM: TeamFilter = 'none';

/** The `errors` key the API uses for a team's name. */
const NAME_KEY = 'name';

type SaveFailure = 'unreadable' | 'unreachable' | 'teamGone';

interface TeamState {
  readonly teams: readonly Team[];
  readonly loadStatus: LoadStatus;
  readonly filter: TeamFilter;
  readonly isSaving: boolean;
  readonly fieldErrors: FieldErrors;
  readonly saveFailure: SaveFailure | null;
  readonly isDeleting: boolean;
  readonly deleteError: string | null;
}

const INITIAL_STATE: TeamState = {
  teams: [],
  loadStatus: 'idle',
  filter: ALL_TEAMS,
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

/** Sorts a failed team save into the API's field errors, a deleted team (404) or a message. */
function classifySaveError(error: unknown): SaveError {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      return { fieldErrors: {}, failure: 'teamGone' };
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

function belongsTo(member: TeamMember, filter: TeamFilter): boolean {
  if (filter === ALL_TEAMS) {
    return true;
  }
  return filter === NO_TEAM ? member.teamId === null : member.teamId === filter;
}

/**
 * The teams of the Resource Pool screen: the list, the filter over the members, and the
 * create, rename, delete and set-members actions. Provided by the feature route next to
 * `ResourcePoolStore`, whose members it keeps in step after each change so nothing is reloaded.
 *
 * A team's member count is counted from the loaded members, so it is always right after a
 * member is added, edited or deleted; the API's count is the fallback until the members load.
 */
@Injectable()
export class TeamStore {
  private readonly api = inject(ResourcePoolApiService);
  private readonly pool = inject(ResourcePoolStore);
  private readonly status = inject(ResourcePoolStatusStore);
  private readonly state = signal<TeamState>(INITIAL_STATE);

  readonly teams = computed<readonly Team[]>(() => {
    const members = this.pool.members();
    const counted = this.pool.loadStatus() === 'loaded';
    return this.state().teams.map((team) =>
      counted
        ? { ...team, memberCount: members.filter((member) => member.teamId === team.id).length }
        : team,
    );
  });
  readonly loadStatus = computed(() => this.state().loadStatus);
  readonly teamFilter = computed(() => this.state().filter);
  readonly filteredMembers = computed(() =>
    this.pool.members().filter((member) => belongsTo(member, this.teamFilter())),
  );
  readonly isSaving = computed(() => this.state().isSaving);
  /** The API's messages for the team name of the last failed save. */
  readonly nameErrors = computed(() => this.state().fieldErrors[NAME_KEY] ?? []);
  readonly isTeamGone = computed(() => this.state().saveFailure === 'teamGone');
  /** A message for a failed save that is not about the name, or null. */
  readonly formError = computed(() => {
    const { saveFailure, fieldErrors } = this.state();
    if (saveFailure === 'unreadable') {
      return SAVE_UNREADABLE_MESSAGE;
    }
    if (saveFailure === 'unreachable') {
      return TEAM_SAVE_UNREACHABLE_MESSAGE;
    }
    const others = Object.entries(fieldErrors)
      .filter(([key]) => key !== NAME_KEY)
      .flatMap(([, messages]) => messages);
    return others.length > 0 ? others.join(' ') : null;
  });
  readonly isDeleting = computed(() => this.state().isDeleting);
  readonly deleteError = computed(() => this.state().deleteError);

  /** Loads the teams. Once loaded, a reload keeps the list on screen and fails silently. */
  async loadTeams(): Promise<void> {
    const isReload = this.state().loadStatus === 'loaded';
    if (!isReload) {
      this.patch({ loadStatus: 'loading' });
    }
    try {
      const teams = await firstValueFrom(this.api.listTeams());
      this.patch({ teams, loadStatus: 'loaded', filter: this.filterAfterLoad(teams) });
    } catch {
      if (!isReload) {
        this.patch({ loadStatus: 'failed' });
      }
    }
  }

  /** Creates a team; the new team, or null when it was not saved. */
  async createTeam(name: string): Promise<Team | null> {
    this.beginSave();
    try {
      const created = await firstValueFrom(this.api.createTeam(name));
      this.patch({ teams: this.sorted([...this.state().teams, created]), isSaving: false });
      this.status.show(teamCreatedMessage(created.name));
      return created;
    } catch (error: unknown) {
      await this.failSave(error);
      return null;
    }
  }

  async renameTeam(id: string, name: string): Promise<SaveOutcome> {
    this.beginSave();
    try {
      const renamed = await firstValueFrom(this.api.renameTeam(id, name));
      this.patch({
        teams: this.sorted(this.state().teams.map((team) => (team.id === id ? renamed : team))),
        isSaving: false,
      });
      this.pool.reflectTeamRenamed(id, renamed.name);
      this.status.show(teamRenamedMessage(renamed.name));
      return 'saved';
    } catch (error: unknown) {
      await this.failSave(error);
      return 'notSaved';
    }
  }

  /** Makes the team's members exactly `memberIds`: the listed members move here. */
  async setTeamMembers(id: string, memberIds: readonly string[]): Promise<SaveOutcome> {
    this.beginSave();
    try {
      const updated = await firstValueFrom(this.api.setTeamMembers(id, memberIds));
      this.pool.reflectTeamMembers(id, updated.name, memberIds);
      this.patch({ isSaving: false });
      this.status.show(teamMembersSavedMessage(updated.name, memberIds.length));
      return 'saved';
    } catch (error: unknown) {
      await this.failSave(error);
      return 'notSaved';
    }
  }

  /**
   * Deletes a team; its members stay in the pool with no team. When the API says the team is
   * already gone (404) the teams are reloaded and the outcome is `alreadyGone`.
   */
  async deleteTeam(id: string): Promise<DeleteOutcome> {
    const team = this.teams().find((candidate) => candidate.id === id);
    if (team === undefined) {
      return 'alreadyGone';
    }
    this.patch({ isDeleting: true, deleteError: null });
    try {
      await firstValueFrom(this.api.deleteTeam(id));
      this.pool.reflectTeamDeleted(id);
      this.patch({
        teams: this.state().teams.filter((candidate) => candidate.id !== id),
        filter: this.teamFilter() === id ? ALL_TEAMS : this.teamFilter(),
        isDeleting: false,
      });
      this.status.show(teamDeletedMessage(team.name, team.memberCount));
      return 'deleted';
    } catch (error: unknown) {
      if (isNotFound(error)) {
        this.patch({ isDeleting: false });
        this.pool.reflectTeamDeleted(id);
        await this.loadTeams();
        return 'alreadyGone';
      }
      this.patch({ isDeleting: false, deleteError: deleteFailedMessage(team.name) });
      return 'failed';
    }
  }

  filterByTeam(filter: TeamFilter): void {
    this.patch({ filter });
    const count = this.filteredMembers().length;
    this.status.announce(filter === ALL_TEAMS ? unfilteredMessage(count) : filteredMessage(count));
  }

  /** Forgets the errors of the last save, for example when a dialog opens or closes. */
  clearSaveErrors(): void {
    this.patch({ fieldErrors: {}, saveFailure: null });
  }

  /** Forgets the API's name messages, because the user changed the name. */
  clearNameErrors(): void {
    this.patch({ fieldErrors: {} });
  }

  clearDeleteError(): void {
    this.patch({ deleteError: null });
  }

  /** The filter stays on a team that still exists; a team that is gone resets it to all. */
  private filterAfterLoad(teams: readonly Team[]): TeamFilter {
    const filter = this.teamFilter();
    const known =
      filter === ALL_TEAMS || filter === NO_TEAM || teams.some((team) => team.id === filter);
    return known ? filter : ALL_TEAMS;
  }

  private sorted(teams: readonly Team[]): readonly Team[] {
    return [...teams].sort((left, right) => left.name.localeCompare(right.name));
  }

  private beginSave(): void {
    this.patch({ isSaving: true, fieldErrors: {}, saveFailure: null });
  }

  private async failSave(error: unknown): Promise<void> {
    const { fieldErrors, failure } = classifySaveError(error);
    this.patch({ isSaving: false, fieldErrors, saveFailure: failure });
    if (failure === 'teamGone') {
      await this.loadTeams();
    }
  }

  private patch(change: Partial<TeamState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}
