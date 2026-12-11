import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type TeamOption } from '../models/planning.model';
import { PlanningApiService } from './planning-api.service';

/** Whether the teams the scope dialog offers are being read, could not be read, or are here. */
export type TeamsState = 'loading' | 'error' | 'ready';

interface PlanningScopeState {
  readonly teams: readonly TeamOption[];
  readonly teamsState: TeamsState;
}

/**
 * The teams a person can plan for. Read each time the scope dialog opens, so a team created a
 * moment ago on the Resource pool page is offered. Provided by the project frame.
 */
@Injectable()
export class PlanningScopeStore {
  private readonly api = inject(PlanningApiService);
  private readonly state = signal<PlanningScopeState>({ teams: [], teamsState: 'loading' });

  readonly teams = computed(() => this.state().teams);
  readonly teamsState = computed(() => this.state().teamsState);

  async loadTeams(): Promise<void> {
    this.state.update((current) => ({ ...current, teamsState: 'loading' }));
    try {
      const teams = await firstValueFrom(this.api.listTeams());
      this.state.set({ teams, teamsState: 'ready' });
    } catch {
      this.state.update((current) => ({ ...current, teamsState: 'error' }));
    }
  }
}
