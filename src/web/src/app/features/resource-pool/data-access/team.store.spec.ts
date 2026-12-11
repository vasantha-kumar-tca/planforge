import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { type Team } from './models/team.model';
import { type TeamMember } from './models/team-member.model';
import { type TeamMemberRules } from './models/team-member-rules.model';
import { ResourcePoolApiService } from './resource-pool-api.service';
import { ResourcePoolStatusStore } from './resource-pool-status.store';
import { ResourcePoolStore } from './resource-pool.store';
import { ALL_TEAMS, NO_TEAM, TeamStore } from './team.store';

const rules: TeamMemberRules = {
  defaultWeeklyCapacityHours: 40,
  maximumWeeklyCapacityHours: 60,
  maximumWeeklyCapacityDecimalPlaces: 2,
  minimumProficiency: 1,
  maximumProficiency: 5,
  minimumYearsOfExperience: 0,
  maximumYearsOfExperience: 50,
  maxTeamNameLength: 60,
};

function member(id: string, name: string, team: Team | null = null): TeamMember {
  return {
    id,
    name,
    weeklyCapacityHours: 40,
    yearsOfExperience: null,
    teamId: team?.id ?? null,
    teamName: team?.name ?? null,
    skills: [],
  };
}

const platform: Team = { id: 'team-platform', name: 'Platform', memberCount: 0 };
const web: Team = { id: 'team-web', name: 'Web', memberCount: 0 };
const zoe = member('id-zoe', 'Zoe', platform);
const adam = member('id-adam', 'Adam', web);
const mei = member('id-mei', 'Mei');

function httpFailure(status: number, error: unknown = null): HttpErrorResponse {
  return new HttpErrorResponse({ status, error });
}

function validationFailure(errors: Record<string, string[]>): HttpErrorResponse {
  return httpFailure(400, { title: 'Invalid', status: 400, errors });
}

describe('TeamStore', () => {
  const api = {
    listMembers: vi.fn<ResourcePoolApiService['listMembers']>(),
    getRules: vi.fn<ResourcePoolApiService['getRules']>(),
    listTeams: vi.fn<ResourcePoolApiService['listTeams']>(),
    createTeam: vi.fn<ResourcePoolApiService['createTeam']>(),
    renameTeam: vi.fn<ResourcePoolApiService['renameTeam']>(),
    deleteTeam: vi.fn<ResourcePoolApiService['deleteTeam']>(),
    setTeamMembers: vi.fn<ResourcePoolApiService['setTeamMembers']>(),
  };
  let store: TeamStore;
  let pool: ResourcePoolStore;
  let status: ResourcePoolStatusStore;

  async function loadWith(teams: Team[], members: TeamMember[]): Promise<void> {
    api.listMembers.mockReturnValue(of(members));
    api.getRules.mockReturnValue(of(rules));
    api.listTeams.mockReturnValue(of(teams));
    await pool.loadPool();
    await store.loadTeams();
  }

  beforeEach(() => {
    Object.values(api).forEach((method) => {
      method.mockReset();
    });
    TestBed.configureTestingModule({
      providers: [
        ResourcePoolStatusStore,
        ResourcePoolStore,
        TeamStore,
        { provide: ResourcePoolApiService, useValue: api },
      ],
    });
    store = TestBed.inject(TeamStore);
    pool = TestBed.inject(ResourcePoolStore);
    status = TestBed.inject(ResourcePoolStatusStore);
  });

  describe('loadTeams', () => {
    it('starts idle with no teams and the All teams filter', () => {
      expect(store.loadStatus()).toBe('idle');
      expect(store.teams()).toEqual([]);
      expect(store.teamFilter()).toBe(ALL_TEAMS);
    });

    it('loads the teams', async () => {
      await loadWith([platform, web], []);

      expect(store.loadStatus()).toBe('loaded');
      expect(store.teams().map((team) => team.name)).toEqual(['Platform', 'Web']);
    });

    it('fails when the teams cannot be read', async () => {
      api.listTeams.mockReturnValue(throwError(() => httpFailure(500)));

      await store.loadTeams();

      expect(store.loadStatus()).toBe('failed');
    });

    it('keeps the list on screen when a reload fails', async () => {
      await loadWith([platform], []);
      api.listTeams.mockReturnValue(throwError(() => httpFailure(500)));

      await store.loadTeams();

      expect(store.loadStatus()).toBe('loaded');
      expect(store.teams()).toHaveLength(1);
    });

    it('counts the members of each team from the loaded members', async () => {
      await loadWith([platform, web], [zoe, adam, member('id-bo', 'Bo', platform)]);

      expect(store.teams().map((team) => team.memberCount)).toEqual([2, 1]);
    });

    it('resets a filter on a team that no longer exists', async () => {
      await loadWith([platform], [zoe]);
      store.filterByTeam(platform.id);
      api.listTeams.mockReturnValue(of([web]));

      await store.loadTeams();

      expect(store.teamFilter()).toBe(ALL_TEAMS);
    });
  });

  describe('the team filter', () => {
    beforeEach(async () => {
      await loadWith([platform, web], [zoe, adam, mei]);
    });

    it('shows every member for All teams', () => {
      expect(store.filteredMembers().map((m) => m.name)).toEqual(['Zoe', 'Adam', 'Mei']);
    });

    it('shows one team', () => {
      store.filterByTeam(web.id);

      expect(store.filteredMembers().map((m) => m.name)).toEqual(['Adam']);
    });

    it('shows the members without a team for No team', () => {
      store.filterByTeam(NO_TEAM);

      expect(store.filteredMembers().map((m) => m.name)).toEqual(['Mei']);
    });

    it('announces the count of a filtered list', () => {
      store.filterByTeam(web.id);

      expect(status.message()).toBe('Filtered: 1 member.');
    });

    it('announces the whole pool for All teams', () => {
      store.filterByTeam(NO_TEAM);
      store.filterByTeam(ALL_TEAMS);

      expect(status.message()).toBe('Showing all 3 members.');
    });
  });

  describe('createTeam', () => {
    it('adds the team in name order and says so', async () => {
      await loadWith([web], []);
      api.createTeam.mockReturnValue(of(platform));

      const created = await store.createTeam('Platform');

      expect(created).toEqual(platform);
      expect(store.teams().map((team) => team.name)).toEqual(['Platform', 'Web']);
      expect(status.message()).toBe('Team Platform created.');
      expect(store.isSaving()).toBe(false);
    });

    it('keeps the API name messages for the form', async () => {
      api.createTeam.mockReturnValue(
        throwError(() => validationFailure({ name: ['A team with this name exists.'] })),
      );

      const created = await store.createTeam('Web');

      expect(created).toBeNull();
      expect(store.nameErrors()).toEqual(['A team with this name exists.']);
      expect(store.formError()).toBeNull();
    });

    it('shows a message when the API cannot be reached', async () => {
      api.createTeam.mockReturnValue(throwError(() => httpFailure(0)));

      await store.createTeam('Web');

      expect(store.formError()).toContain('Could not save the team');
    });

    it('forgets the name messages once they are cleared', async () => {
      api.createTeam.mockReturnValue(throwError(() => validationFailure({ name: ['Too long.'] })));
      await store.createTeam('x');

      store.clearNameErrors();

      expect(store.nameErrors()).toEqual([]);
    });
  });

  describe('renameTeam', () => {
    it('renames the team and its members', async () => {
      await loadWith([platform], [zoe]);
      api.renameTeam.mockReturnValue(of({ ...platform, name: 'Core' }));

      const outcome = await store.renameTeam(platform.id, 'Core');

      expect(outcome).toBe('saved');
      expect(store.teams().at(0)?.name).toBe('Core');
      expect(pool.members().at(0)?.teamName).toBe('Core');
      expect(status.message()).toBe('Team renamed to Core.');
    });

    it('reloads the teams and reports the team gone on a 404', async () => {
      await loadWith([platform], []);
      api.renameTeam.mockReturnValue(throwError(() => httpFailure(404)));
      api.listTeams.mockReturnValue(of([]));

      const outcome = await store.renameTeam(platform.id, 'Core');

      expect(outcome).toBe('notSaved');
      expect(store.isTeamGone()).toBe(true);
      expect(store.teams()).toEqual([]);
    });
  });

  describe('setTeamMembers', () => {
    it('moves the listed members into the team and the others out', async () => {
      await loadWith([platform, web], [zoe, adam, mei]);
      api.setTeamMembers.mockReturnValue(of(platform));

      const outcome = await store.setTeamMembers(platform.id, [mei.id]);

      expect(outcome).toBe('saved');
      const teamOf = (id: string): string | null =>
        pool.members().find((m) => m.id === id)?.teamId ?? null;
      expect(teamOf(mei.id)).toBe(platform.id);
      expect(teamOf(zoe.id)).toBeNull();
      expect(teamOf(adam.id)).toBe(web.id);
      expect(status.message()).toBe('Platform now has 1 member.');
    });

    it('reports notSaved when the API refuses', async () => {
      await loadWith([platform], [zoe]);
      api.setTeamMembers.mockReturnValue(throwError(() => httpFailure(500)));

      expect(await store.setTeamMembers(platform.id, [])).toBe('notSaved');
      expect(store.formError()).not.toBeNull();
    });
  });

  describe('deleteTeam', () => {
    it('removes the team and leaves its members without a team', async () => {
      await loadWith([platform], [zoe]);
      api.deleteTeam.mockReturnValue(of(null));

      const outcome = await store.deleteTeam(platform.id);

      expect(outcome).toBe('deleted');
      expect(store.teams()).toEqual([]);
      expect(pool.members().at(0)?.teamId).toBeNull();
      expect(status.message()).toBe('Team Platform deleted. Its 1 member now has no team.');
    });

    it('goes back to All teams when the filtered team is deleted', async () => {
      await loadWith([platform], [zoe]);
      store.filterByTeam(platform.id);
      api.deleteTeam.mockReturnValue(of(null));

      await store.deleteTeam(platform.id);

      expect(store.teamFilter()).toBe(ALL_TEAMS);
    });

    it('says already gone for an unknown team without calling the API', async () => {
      await loadWith([], []);

      expect(await store.deleteTeam('missing')).toBe('alreadyGone');
      expect(api.deleteTeam).not.toHaveBeenCalled();
    });

    it('reloads on a 404 and reports the team already gone', async () => {
      await loadWith([platform], []);
      api.deleteTeam.mockReturnValue(throwError(() => httpFailure(404)));
      api.listTeams.mockReturnValue(of([]));

      expect(await store.deleteTeam(platform.id)).toBe('alreadyGone');
      expect(store.teams()).toEqual([]);
    });

    it('keeps the team and says why when the delete fails', async () => {
      await loadWith([platform], []);
      api.deleteTeam.mockReturnValue(throwError(() => httpFailure(500)));

      expect(await store.deleteTeam(platform.id)).toBe('failed');
      expect(store.teams()).toHaveLength(1);
      expect(store.deleteError()).not.toBeNull();
      expect(store.isDeleting()).toBe(false);

      store.clearDeleteError();
      expect(store.deleteError()).toBeNull();
    });
  });
});
