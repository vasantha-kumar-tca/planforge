import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { type TeamMember } from './models/team-member.model';
import { type TeamMemberRules } from './models/team-member-rules.model';
import { ResourcePoolApiService } from './resource-pool-api.service';
import { ResourcePoolStatusStore } from './resource-pool-status.store';
import { ResourcePoolStore } from './resource-pool.store';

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

function member(id: string, name: string, hours = 40): TeamMember {
  return {
    id,
    name,
    weeklyCapacityHours: hours,
    yearsOfExperience: null,
    teamId: null,
    teamName: null,
    skills: [{ name: 'C#', proficiency: 4, yearsOfExperience: null }],
  };
}

const zoe = member('id-zoe', 'Zoe');
const adam = member('id-adam', 'Adam');
const request = {
  name: 'Mei Lin',
  weeklyCapacityHours: 32,
  yearsOfExperience: null,
  teamId: null,
  skills: [{ name: 'Python', proficiency: 5, yearsOfExperience: null }],
};

function httpFailure(status: number, error: unknown = null): HttpErrorResponse {
  return new HttpErrorResponse({ status, error });
}

describe('ResourcePoolStore', () => {
  const api = {
    listMembers: vi.fn<ResourcePoolApiService['listMembers']>(),
    getRules: vi.fn<ResourcePoolApiService['getRules']>(),
    addMember: vi.fn<ResourcePoolApiService['addMember']>(),
    updateMember: vi.fn<ResourcePoolApiService['updateMember']>(),
    deleteMember: vi.fn<ResourcePoolApiService['deleteMember']>(),
    getPoolSkills: vi.fn<ResourcePoolApiService['getPoolSkills']>(),
  };
  let store: ResourcePoolStore;

  async function loadPoolWith(...members: TeamMember[]): Promise<void> {
    api.listMembers.mockReturnValue(of(members));
    api.getRules.mockReturnValue(of(rules));
    await store.loadPool();
  }

  beforeEach(() => {
    Object.values(api).forEach((method) => {
      method.mockReset();
    });
    TestBed.configureTestingModule({
      providers: [
        ResourcePoolStatusStore,
        ResourcePoolStore,
        { provide: ResourcePoolApiService, useValue: api },
      ],
    });
    store = TestBed.inject(ResourcePoolStore);
  });

  describe('loadPool', () => {
    it('starts idle, with no members and no rules', () => {
      expect(store.loadStatus()).toBe('idle');
      expect(store.members()).toEqual([]);
      expect(store.rules()).toBeNull();
    });

    it('is loading until both requests answer, then keeps the API order', async () => {
      const members = new Subject<TeamMember[]>();
      api.listMembers.mockReturnValue(members);
      api.getRules.mockReturnValue(of(rules));

      const loading = store.loadPool();

      expect(store.loadStatus()).toBe('loading');

      members.next([zoe, adam]);
      members.complete();
      await loading;

      expect(store.loadStatus()).toBe('loaded');
      expect(store.members()).toEqual([zoe, adam]);
      expect(store.memberCount()).toBe(2);
      expect(store.rules()).toEqual(rules);
    });

    it('fails as a whole when either request fails', async () => {
      api.listMembers.mockReturnValue(of([zoe]));
      api.getRules.mockReturnValue(throwError(() => httpFailure(500)));

      await store.loadPool();

      expect(store.loadStatus()).toBe('failed');
      expect(store.members()).toEqual([]);
    });

    it('can be tried again after a failure', async () => {
      api.listMembers.mockReturnValue(throwError(() => httpFailure(0)));
      api.getRules.mockReturnValue(of(rules));
      await store.loadPool();

      await loadPoolWith(zoe);

      expect(store.loadStatus()).toBe('loaded');
      expect(store.members()).toEqual([zoe]);
    });
  });

  describe('addMember', () => {
    beforeEach(async () => {
      await loadPoolWith(zoe, adam);
    });

    it('appends the created member at the end without sorting, and says so', async () => {
      const created = member('id-mei', 'Mei Lin', 32);
      api.addMember.mockReturnValue(of(created));

      const outcome = await store.addMember(request);

      expect(outcome).toBe('saved');
      expect(api.addMember).toHaveBeenCalledWith(request);
      expect(store.members()).toEqual([zoe, adam, created]);
      expect(store.statusMessage()).toBe('Added Mei Lin to the resource pool.');
      expect(store.isSaving()).toBe(false);
    });

    it('is saving while the request is in flight', async () => {
      const created = new Subject<TeamMember>();
      api.addMember.mockReturnValue(created);

      const saving = store.addMember(request);

      expect(store.isSaving()).toBe(true);

      created.next(member('id-mei', 'Mei Lin'));
      created.complete();
      await saving;

      expect(store.isSaving()).toBe(false);
    });

    it('keeps the list and exposes the API errors under the keys the API sends', async () => {
      const errors = {
        weeklyCapacityHours: ['Weekly capacity can have at most 2 decimal places.'],
        'skills[1].name': ["' c# ' is the same skill as 'C#'."],
      };
      api.addMember.mockReturnValue(
        throwError(() => httpFailure(400, { title: 'Invalid', status: 400, errors })),
      );

      const outcome = await store.addMember(request);

      expect(outcome).toBe('notSaved');
      expect(store.fieldErrors()).toEqual(errors);
      expect(store.formError()).toBeNull();
      expect(store.members()).toEqual([zoe, adam]);
      expect(store.isSaving()).toBe(false);
      expect(store.statusMessage()).toBeNull();
    });

    it('asks to try again when the 400 has no field errors (malformed request)', async () => {
      api.addMember.mockReturnValue(
        throwError(() => httpFailure(400, { title: 'Bad Request', status: 400 })),
      );

      await store.addMember(request);

      expect(store.fieldErrors()).toEqual({});
      expect(store.formError()).toBe(
        'The request could not be read. Try Save again; if it keeps failing, reload the page.',
      );
    });

    it.each([0, 500])(
      'says the API may be down when the request fails with status %s',
      async (status) => {
        api.addMember.mockReturnValue(throwError(() => httpFailure(status)));

        await store.addMember(request);

        expect(store.formError()).toBe(
          'Could not save the team member. Your changes are still here; try Save again. If it keeps failing, check that the ReqMapper API is running.',
        );
        expect(store.isMemberGone()).toBe(false);
      },
    );

    it('forgets the previous failure when the next save starts', async () => {
      api.addMember.mockReturnValueOnce(throwError(() => httpFailure(0)));
      await store.addMember(request);
      api.addMember.mockReturnValueOnce(of(member('id-mei', 'Mei Lin')));

      await store.addMember(request);

      expect(store.formError()).toBeNull();
    });
  });

  describe('updateMember', () => {
    beforeEach(async () => {
      await loadPoolWith(zoe, adam);
    });

    it('replaces the member in place without sorting, and says so', async () => {
      const renamed = member('id-zoe', 'Zzz Renamed', 37.5);
      api.updateMember.mockReturnValue(of(renamed));

      const outcome = await store.updateMember('id-zoe', request);

      expect(outcome).toBe('saved');
      expect(api.updateMember).toHaveBeenCalledWith('id-zoe', request);
      expect(store.members()).toEqual([renamed, adam]);
      expect(store.statusMessage()).toBe('Saved changes to Zzz Renamed.');
    });

    it('keeps the list and exposes the API errors', async () => {
      const errors = { name: ['Enter a name.'] };
      api.updateMember.mockReturnValue(
        throwError(() => httpFailure(400, { title: 'Invalid', status: 400, errors })),
      );

      const outcome = await store.updateMember('id-zoe', request);

      expect(outcome).toBe('notSaved');
      expect(store.fieldErrors()).toEqual(errors);
      expect(store.members()).toEqual([zoe, adam]);
    });

    it('reports a member deleted meanwhile (404) without field errors or a form message', async () => {
      api.updateMember.mockReturnValue(throwError(() => httpFailure(404)));

      await store.updateMember('id-zoe', request);

      expect(store.isMemberGone()).toBe(true);
      expect(store.fieldErrors()).toEqual({});
      expect(store.formError()).toBeNull();
    });
  });

  describe('clearing errors', () => {
    beforeEach(async () => {
      await loadPoolWith(zoe);
      api.addMember.mockReturnValue(
        throwError(() =>
          httpFailure(400, {
            title: 'Invalid',
            status: 400,
            errors: { name: ['Enter a name.'], skills: ['Add at least one skill.'] },
          }),
        ),
      );
      await store.addMember(request);
    });

    it('drops the error of one field and keeps the others', () => {
      store.clearFieldError('name');

      expect(store.fieldErrors()).toEqual({ skills: ['Add at least one skill.'] });
    });

    it('ignores a field that has no error', () => {
      const before = store.fieldErrors();

      store.clearFieldError('weeklyCapacityHours');

      expect(store.fieldErrors()).toBe(before);
    });

    it('drops every save error at once', () => {
      store.clearSaveErrors();

      expect(store.fieldErrors()).toEqual({});
      expect(store.formError()).toBeNull();
      expect(store.isMemberGone()).toBe(false);
    });
  });

  describe('deleteMember', () => {
    beforeEach(async () => {
      await loadPoolWith(zoe, adam);
    });

    it('removes the member and says so', async () => {
      api.deleteMember.mockReturnValue(of(null));

      const outcome = await store.deleteMember('id-zoe');

      expect(outcome).toBe('deleted');
      expect(api.deleteMember).toHaveBeenCalledWith('id-zoe');
      expect(store.members()).toEqual([adam]);
      expect(store.statusMessage()).toBe('Deleted Zoe.');
      expect(store.isDeleting()).toBe(false);
    });

    it('is deleting while the request is in flight', async () => {
      const deleted = new Subject<null>();
      api.deleteMember.mockReturnValue(deleted);

      const deleting = store.deleteMember('id-zoe');

      expect(store.isDeleting()).toBe(true);

      deleted.next(null);
      deleted.complete();
      await deleting;

      expect(store.isDeleting()).toBe(false);
    });

    it('keeps the member and offers a retry when the request fails', async () => {
      api.deleteMember.mockReturnValue(throwError(() => httpFailure(500)));

      const outcome = await store.deleteMember('id-zoe');

      expect(outcome).toBe('failed');
      expect(store.members()).toEqual([zoe, adam]);
      expect(store.deleteError()).toBe('Could not delete Zoe. Try again.');
      expect(store.isDeleting()).toBe(false);

      store.clearDeleteError();

      expect(store.deleteError()).toBeNull();
    });

    it('reloads the pool when the member is already gone (404) and says so', async () => {
      api.deleteMember.mockReturnValue(throwError(() => httpFailure(404)));
      api.listMembers.mockReturnValue(of([adam]));

      const outcome = await store.deleteMember('id-zoe');

      expect(outcome).toBe('alreadyGone');
      expect(store.members()).toEqual([adam]);
      expect(store.statusMessage()).toBe('Zoe was already removed from the resource pool.');
      expect(store.isDeleting()).toBe(false);
    });

    it('sends no request for a member that is not in the list', async () => {
      const outcome = await store.deleteMember('id-unknown');

      expect(outcome).toBe('alreadyGone');
      expect(api.deleteMember).not.toHaveBeenCalled();
    });
  });

  describe('status message', () => {
    beforeEach(async () => {
      await loadPoolWith(zoe, adam);
      api.deleteMember.mockReturnValue(of(null));
      await store.deleteMember('id-zoe');
    });

    it('stays until the user starts the next action', () => {
      expect(store.statusMessage()).toBe('Deleted Zoe.');
    });

    it('is cleared when asked', () => {
      store.clearStatusMessage();

      expect(store.statusMessage()).toBeNull();
    });

    it('is cleared when the pool is loaded again', async () => {
      await loadPoolWith(adam);

      expect(store.statusMessage()).toBeNull();
    });
  });

  describe('skill counts (they live on the Skills page now)', () => {
    beforeEach(async () => {
      await loadPoolWith(zoe, adam);
    });

    it('does not load skill counts after a member is added, edited or deleted', async () => {
      api.addMember.mockReturnValue(of(member('id-mei', 'Mei Lin', 32)));
      api.updateMember.mockReturnValue(of(member('id-zoe', 'Zoe Q', 30)));
      api.deleteMember.mockReturnValue(of(null));

      await store.addMember(request);
      await store.updateMember('id-zoe', request);
      await store.deleteMember('id-adam');

      expect(api.getPoolSkills).not.toHaveBeenCalled();
    });

    it('does not load skill counts when the member was already gone', async () => {
      api.deleteMember.mockReturnValue(throwError(() => httpFailure(404)));

      await store.deleteMember('id-zoe');

      expect(api.getPoolSkills).not.toHaveBeenCalled();
    });

    it('keeps the saved status after an add: nothing else can fail it', async () => {
      api.addMember.mockReturnValue(of(member('id-mei', 'Mei Lin', 32)));

      const outcome = await store.addMember(request);

      expect(outcome).toBe('saved');
      expect(store.statusMessage()).toBe('Added Mei Lin to the resource pool.');
    });
  });
  describe('keeping members in step with team changes', () => {
    const inTeam = { ...zoe, teamId: 'team-1', teamName: 'Platform' };

    it('renames the team on its members only', async () => {
      await loadPoolWith(inTeam, adam);

      store.reflectTeamRenamed('team-1', 'Core');

      expect(store.members().map((m) => m.teamName)).toEqual(['Core', null]);
    });

    it('leaves the members of a deleted team without a team', async () => {
      await loadPoolWith(inTeam, adam);

      store.reflectTeamDeleted('team-1');

      expect(store.members().map((m) => m.teamId)).toEqual([null, null]);
    });

    it('moves the listed members in and the other former members out', async () => {
      await loadPoolWith(inTeam, adam);

      store.reflectTeamMembers('team-1', 'Platform', [adam.id]);

      expect(store.members().map((m) => m.teamId)).toEqual([null, 'team-1']);
    });
  });
});
