import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { type TeamOption } from '../models/planning.model';
import { PlanningApiService } from './planning-api.service';
import { PlanningScopeStore } from './planning-scope.store';

const PAYMENTS: TeamOption = { id: 't-1', name: 'Payments', memberCount: 3 };

describe('PlanningScopeStore', () => {
  const api = { listTeams: vi.fn() };

  function createStore(): PlanningScopeStore {
    TestBed.configureTestingModule({
      providers: [PlanningScopeStore, { provide: PlanningApiService, useValue: api }],
    });
    return TestBed.inject(PlanningScopeStore);
  }

  beforeEach(() => {
    api.listTeams.mockReset();
  });

  it('starts loading with no teams', () => {
    const store = createStore();

    expect(store.teamsState()).toBe('loading');
    expect(store.teams()).toEqual([]);
  });

  it('holds the teams once read', async () => {
    api.listTeams.mockReturnValue(of([PAYMENTS]));
    const store = createStore();

    await store.loadTeams();

    expect(store.teamsState()).toBe('ready');
    expect(store.teams()).toEqual([PAYMENTS]);
  });

  it('reports an error when the teams cannot be read, and recovers on a retry', async () => {
    api.listTeams.mockReturnValueOnce(throwError(() => new Error('offline')));
    const store = createStore();

    await store.loadTeams();
    expect(store.teamsState()).toBe('error');

    api.listTeams.mockReturnValueOnce(of([PAYMENTS]));
    await store.loadTeams();
    expect(store.teamsState()).toBe('ready');
    expect(store.teams()).toEqual([PAYMENTS]);
  });
});
