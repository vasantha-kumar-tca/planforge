import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import {
  type PoolSkill,
  type SkillAliasGroup,
  type SkillAliasSuggestionsResponse,
} from '../models/skill-alias.model';
import { ResourcePoolApiService } from './resource-pool-api.service';
import { ResourcePoolStatusStore } from './resource-pool-status.store';
import { SkillAliasStore } from './skill-alias.store';

function group(
  id: string,
  canonicalName: string,
  status: SkillAliasGroup['status'],
): SkillAliasGroup {
  return { id, canonicalName, aliases: ['C#', 'ASP.NET Core'], status };
}

const suggested = group('g-1', '.NET', 'Suggested');
const second = group('g-2', 'JS', 'Suggested');
const rejected = group('g-3', 'Old', 'Rejected');
const confirmed = group('g-4', 'Cloud', 'Confirmed');

const beforeCounts: PoolSkill[] = [
  { name: '.NET', holderCount: 1, aliasGroupId: null, aliases: [] },
  { name: 'C#', holderCount: 3, aliasGroupId: null, aliases: [] },
];
const afterCounts: PoolSkill[] = [
  { name: '.NET', holderCount: 3, aliasGroupId: 'g-1', aliases: ['C#', 'ASP.NET Core'] },
];

const request = { canonicalName: '.NET', aliases: ['C#'] };

function problem(status: number, extra: Record<string, unknown> = {}): HttpErrorResponse {
  return new HttpErrorResponse({
    status,
    error: { title: 'Problem', status, ...extra },
  });
}

describe('SkillAliasStore', () => {
  const api = {
    getPoolSkills: vi.fn<ResourcePoolApiService['getPoolSkills']>(),
    listAliasGroups: vi.fn<ResourcePoolApiService['listAliasGroups']>(),
    createAliasGroup: vi.fn<ResourcePoolApiService['createAliasGroup']>(),
    updateAliasGroup: vi.fn<ResourcePoolApiService['updateAliasGroup']>(),
    deleteAliasGroup: vi.fn<ResourcePoolApiService['deleteAliasGroup']>(),
    confirmAliasGroup: vi.fn<ResourcePoolApiService['confirmAliasGroup']>(),
    rejectAliasGroup: vi.fn<ResourcePoolApiService['rejectAliasGroup']>(),
    suggestAliases: vi.fn<ResourcePoolApiService['suggestAliases']>(),
  };
  let store: SkillAliasStore;
  let status: ResourcePoolStatusStore;

  async function loadWith(groups: SkillAliasGroup[], skills = beforeCounts): Promise<void> {
    api.getPoolSkills.mockReturnValue(of({ skills }));
    api.listAliasGroups.mockReturnValue(of(groups));
    await store.loadSkillsAndGroups();
  }

  beforeEach(() => {
    Object.values(api).forEach((method) => {
      method.mockReset();
    });
    TestBed.configureTestingModule({
      providers: [
        ResourcePoolStatusStore,
        SkillAliasStore,
        { provide: ResourcePoolApiService, useValue: api },
      ],
    });
    store = TestBed.inject(SkillAliasStore);
    status = TestBed.inject(ResourcePoolStatusStore);
  });

  describe('loading', () => {
    it('starts idle and empty', () => {
      expect(store.loadStatus()).toBe('idle');
      expect(store.skills()).toEqual([]);
      expect(store.groups()).toEqual([]);
    });

    it('is loading until both requests answer, then keeps the server order', async () => {
      const skills = new Subject<{ skills: PoolSkill[] }>();
      api.getPoolSkills.mockReturnValue(skills);
      api.listAliasGroups.mockReturnValue(of([suggested]));

      const loading = store.loadSkillsAndGroups();

      expect(store.loadStatus()).toBe('loading');

      skills.next({ skills: beforeCounts });
      skills.complete();
      await loading;

      expect(store.loadStatus()).toBe('loaded');
      expect(store.skills()).toEqual(beforeCounts);
      expect(store.groups()).toEqual([suggested]);
    });

    it('fails as a whole when either request fails, and can try again', async () => {
      api.getPoolSkills.mockReturnValue(of({ skills: beforeCounts }));
      api.listAliasGroups.mockReturnValue(throwError(() => problem(500)));

      await store.loadSkillsAndGroups();

      expect(store.loadStatus()).toBe('failed');

      await loadWith([suggested]);

      expect(store.loadStatus()).toBe('loaded');
    });

    it('lists only Suggested groups for review: Rejected and Confirmed are never cards', async () => {
      await loadWith([suggested, rejected, confirmed, second]);

      expect(store.suggestedGroups()).toEqual([suggested, second]);
    });

    it('keeps the rows on screen while a reload runs', async () => {
      await loadWith([suggested]);
      const skills = new Subject<{ skills: PoolSkill[] }>();
      api.getPoolSkills.mockReturnValue(skills);

      const reloading = store.reloadSkillsAndGroups();

      expect(store.loadStatus()).toBe('loaded');
      expect(store.skills()).toEqual(beforeCounts);

      skills.next({ skills: afterCounts });
      skills.complete();
      await reloading;

      expect(store.skills()).toEqual(afterCounts);
    });
  });

  describe('suggestAliases', () => {
    const response: SkillAliasSuggestionsResponse = {
      createdGroups: [suggested],
      consideredSkillCount: 4,
      discardedGroupCount: 0,
    };

    beforeEach(async () => {
      await loadWith([]);
    });

    it('is suggesting while the request runs, then reloads and says how many it found', async () => {
      const pending = new Subject<SkillAliasSuggestionsResponse>();
      api.suggestAliases.mockReturnValue(pending);
      api.listAliasGroups.mockReturnValue(of([suggested]));
      status.show('old message');

      const run = store.suggestAliases();

      expect(store.isSuggesting()).toBe(true);
      expect(status.message()).toBeNull();

      pending.next(response);
      pending.complete();
      await run;

      expect(store.isSuggesting()).toBe(false);
      expect(store.suggestedGroups()).toEqual([suggested]);
      expect(status.message()).toBe(
        'The assistant suggested 1 alias group. Review it under Alias suggestions to review.',
      );
      expect(api.getPoolSkills).toHaveBeenCalledTimes(2);
    });

    it('ignores a second request while one is running', async () => {
      api.suggestAliases.mockReturnValue(new Subject());

      void store.suggestAliases();
      await store.suggestAliases();

      expect(api.suggestAliases).toHaveBeenCalledTimes(1);
    });

    it('says so when nothing new was suggested', async () => {
      api.suggestAliases.mockReturnValue(
        of({ createdGroups: [], consideredSkillCount: 0, discardedGroupCount: 2 }),
      );

      await store.suggestAliases();

      expect(status.message()).toBe(
        'No new suggestions. Every skill is already in a confirmed group or waiting for your review. 2 suggestions were left out because they repeated or overlapped existing groups.',
      );
    });

    it.each([
      ['SkillAliases.LlmNotConfigured', 'notConfigured'],
      ['SkillAliases.LlmUnavailable', 'unavailable'],
      ['SkillAliases.InvalidModelResponse', 'invalidResponse'],
    ])('maps the 503 code %s to %s, ignoring the detail text', async (code, failure) => {
      api.suggestAliases.mockReturnValue(
        throwError(() => problem(503, { detail: 'Misleading text', code })),
      );

      await store.suggestAliases();

      expect(store.suggestFailure()).toBe(failure);
      expect(store.isSuggesting()).toBe(false);
    });

    it('treats a network failure and an unknown code as unreachable', async () => {
      api.suggestAliases.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
      await store.suggestAliases();

      expect(store.suggestFailure()).toBe('unreachable');

      api.suggestAliases.mockReturnValue(throwError(() => problem(503)));
      await store.suggestAliases();

      expect(store.suggestFailure()).toBe('unreachable');
    });

    it('clears the failure when asked again, and on demand', async () => {
      api.suggestAliases.mockReturnValue(throwError(() => problem(503)));
      await store.suggestAliases();

      api.suggestAliases.mockReturnValue(of(response));
      await store.suggestAliases();

      expect(store.suggestFailure()).toBeNull();

      api.suggestAliases.mockReturnValue(throwError(() => problem(503)));
      await store.suggestAliases();
      store.clearSuggestFailure();

      expect(store.suggestFailure()).toBeNull();
    });
  });

  describe('confirmGroup and rejectGroup', () => {
    beforeEach(async () => {
      await loadWith([suggested, second]);
    });

    it('confirms, reloads the counts and the groups, and says so', async () => {
      api.confirmAliasGroup.mockReturnValue(of({ ...suggested, status: 'Confirmed' }));
      api.getPoolSkills.mockReturnValue(of({ skills: afterCounts }));
      api.listAliasGroups.mockReturnValue(of([{ ...suggested, status: 'Confirmed' }, second]));

      const outcome = await store.confirmGroup('g-1');

      expect(outcome).toBe('done');
      expect(api.confirmAliasGroup).toHaveBeenCalledWith('g-1');
      expect(store.skills()).toEqual(afterCounts);
      expect(store.suggestedGroups()).toEqual([second]);
      expect(status.message()).toBe('Confirmed the alias group .NET. Skill counts are updated.');
      expect(store.busySuggestion()).toBeNull();
      expect(store.lastChangedGroupId()).toBe('g-1');
    });

    it('is busy with the pressed action while the request runs', async () => {
      const pending = new Subject<SkillAliasGroup>();
      api.rejectAliasGroup.mockReturnValue(pending);

      const run = store.rejectGroup('g-2');

      expect(store.busySuggestion()).toEqual({ groupId: 'g-2', action: 'reject' });

      pending.next({ ...second, status: 'Rejected' });
      pending.complete();
      await run;

      expect(store.busySuggestion()).toBeNull();
    });

    it('rejects at once through the API and says the suggestion will not return', async () => {
      api.rejectAliasGroup.mockReturnValue(of({ ...second, status: 'Rejected' }));
      api.listAliasGroups.mockReturnValue(of([suggested, { ...second, status: 'Rejected' }]));

      const outcome = await store.rejectGroup('g-2');

      expect(outcome).toBe('done');
      expect(store.suggestedGroups()).toEqual([suggested]);
      expect(status.message()).toBe('Rejected the suggestion JS. It will not be suggested again.');
    });

    it('shows the API text of a 409 overlap under the card, and keeps the card', async () => {
      const text = "'C#' is already in the confirmed group '.NET'.";
      api.confirmAliasGroup.mockReturnValue(
        throwError(() =>
          problem(409, {
            detail: text,
            code: 'SkillAliases.SkillAlreadyInConfirmedGroup',
          }),
        ),
      );

      const outcome = await store.confirmGroup('g-1');

      expect(outcome).toBe('failed');
      expect(store.suggestionErrors()).toEqual({ 'g-1': text });
      expect(store.suggestedGroups()).toEqual([suggested, second]);
    });

    it('clears a card error when the user acts on that card again', async () => {
      api.confirmAliasGroup.mockReturnValue(throwError(() => problem(409, { detail: 'Overlap.' })));
      await store.confirmGroup('g-1');
      api.confirmAliasGroup.mockReturnValue(new Subject());

      void store.confirmGroup('g-1');

      expect(store.suggestionErrors()).toEqual({});
    });

    it.each([
      ['confirm', 'Could not confirm the suggestion .NET. Try again.'],
      ['reject', 'Could not reject the suggestion .NET. Try again.'],
    ] as const)('says "%s" failed on a network error', async (action, message) => {
      const failure = throwError(() => new HttpErrorResponse({ status: 0 }));
      api.confirmAliasGroup.mockReturnValue(failure);
      api.rejectAliasGroup.mockReturnValue(failure);

      const outcome =
        action === 'confirm' ? await store.confirmGroup('g-1') : await store.rejectGroup('g-1');

      expect(outcome).toBe('failed');
      expect(store.suggestionErrors()).toEqual({ 'g-1': message });
    });

    it('reloads and says it was already handled on a 409 NotSuggested', async () => {
      api.confirmAliasGroup.mockReturnValue(
        throwError(() => problem(409, { code: 'SkillAliases.NotSuggested' })),
      );
      api.listAliasGroups.mockReturnValue(of([second]));

      const outcome = await store.confirmGroup('g-1');

      expect(outcome).toBe('alreadyHandled');
      expect(status.message()).toBe('This suggestion was already handled. The list is up to date.');
      expect(store.suggestedGroups()).toEqual([second]);
    });

    it('reloads and says the group no longer exists on a 404', async () => {
      api.rejectAliasGroup.mockReturnValue(throwError(() => problem(404)));
      api.listAliasGroups.mockReturnValue(of([second]));

      const outcome = await store.rejectGroup('g-1');

      expect(outcome).toBe('alreadyHandled');
      expect(status.message()).toBe('This alias group no longer exists.');
      expect(store.suggestedGroups()).toEqual([second]);
    });
  });

  describe('createGroup and updateGroup', () => {
    beforeEach(async () => {
      await loadWith([suggested]);
    });

    it('creates with the request as typed, reloads, and says so', async () => {
      api.createAliasGroup.mockReturnValue(of({ ...confirmed, canonicalName: '.NET' }));

      const outcome = await store.createGroup(request);

      expect(outcome).toBe('saved');
      expect(api.createAliasGroup).toHaveBeenCalledWith(request);
      expect(status.message()).toBe('Created the alias group .NET. Skill counts are updated.');
      expect(store.isSaving()).toBe(false);
      expect(store.lastChangedGroupId()).toBe(confirmed.id);
    });

    it('reports no changed group when the save fails', async () => {
      api.createAliasGroup.mockReturnValue(throwError(() => problem(400)));

      await store.createGroup(request);

      expect(store.lastChangedGroupId()).toBeNull();
    });

    it('is saving while the request runs', async () => {
      const pending = new Subject<SkillAliasGroup>();
      api.createAliasGroup.mockReturnValue(pending);

      const run = store.createGroup(request);

      expect(store.isSaving()).toBe(true);

      pending.next(confirmed);
      pending.complete();
      await run;

      expect(store.isSaving()).toBe(false);
    });

    it('saves an edited suggestion with PUT only and calls no confirm', async () => {
      api.updateAliasGroup.mockReturnValue(of(suggested));

      const outcome = await store.updateGroup('g-1', request);

      expect(outcome).toBe('saved');
      expect(api.updateAliasGroup).toHaveBeenCalledWith('g-1', request);
      expect(api.confirmAliasGroup).not.toHaveBeenCalled();
      expect(status.message()).toBe('Saved changes to the suggestion .NET.');
    });

    it('says the counts are updated after an edit of a confirmed group', async () => {
      await loadWith([confirmed]);
      api.updateAliasGroup.mockReturnValue(of(confirmed));

      await store.updateGroup('g-4', request);

      expect(status.message()).toBe(
        'Saved changes to the alias group Cloud. Skill counts are updated.',
      );
    });

    it('exposes the API errors under the keys the API sends, and saves nothing', async () => {
      const errors = { canonicalName: ['Enter a name.'], 'aliases[1]': ['Duplicate.'] };
      api.createAliasGroup.mockReturnValue(throwError(() => problem(400, { errors })));

      const outcome = await store.createGroup(request);

      expect(outcome).toBe('notSaved');
      expect(store.fieldErrors()).toEqual(errors);
      expect(store.formError()).toBeNull();
      expect(status.message()).toBeNull();
    });

    it('shows the API text of a 409 as the form error', async () => {
      api.updateAliasGroup.mockReturnValue(
        throwError(() => problem(409, { detail: 'A rejected group cannot be edited.' })),
      );

      await store.updateGroup('g-1', request);

      expect(store.formError()).toBe('A rejected group cannot be edited.');
      expect(store.fieldErrors()).toEqual({});
    });

    it.each([
      ['a network failure', new HttpErrorResponse({ status: 0 })],
      ['a 500', problem(500)],
      ['a 400 without errors', problem(400)],
    ])('shows the general message for %s', async (_name, failure) => {
      api.createAliasGroup.mockReturnValue(throwError(() => failure));

      await store.createGroup(request);

      expect(store.formError()).toContain('Could not save the alias group.');
    });

    it('marks the group as gone on a 404', async () => {
      api.updateAliasGroup.mockReturnValue(throwError(() => problem(404)));

      const outcome = await store.updateGroup('g-1', request);

      expect(outcome).toBe('notSaved');
      expect(store.isGroupGone()).toBe(true);
    });

    it('forgets form errors, one field at a time and all at once', async () => {
      api.createAliasGroup.mockReturnValue(
        throwError(() => problem(400, { errors: { canonicalName: ['x'], aliases: ['y'] } })),
      );
      await store.createGroup(request);

      store.clearFieldError('canonicalName');

      expect(store.fieldErrors()).toEqual({ aliases: ['y'] });

      store.clearFormErrors();

      expect(store.fieldErrors()).toEqual({});
      expect(store.isGroupGone()).toBe(false);
    });
  });

  describe('deleteGroup', () => {
    beforeEach(async () => {
      await loadWith([confirmed]);
    });

    it('deletes, reloads and says the skills count separately again', async () => {
      api.deleteAliasGroup.mockReturnValue(of(null));

      const outcome = await store.deleteGroup('g-4');

      expect(outcome).toBe('deleted');
      expect(api.deleteAliasGroup).toHaveBeenCalledWith('g-4');
      expect(status.message()).toBe(
        'Deleted the alias group Cloud. Its skills are counted separately again.',
      );
      expect(store.isDeleting()).toBe(false);
    });

    it('is deleting while the request runs', async () => {
      const pending = new Subject<null>();
      api.deleteAliasGroup.mockReturnValue(pending);

      const run = store.deleteGroup('g-4');

      expect(store.isDeleting()).toBe(true);

      pending.next(null);
      pending.complete();
      await run;

      expect(store.isDeleting()).toBe(false);
    });

    it('reloads and says it was already deleted on a 404', async () => {
      api.deleteAliasGroup.mockReturnValue(throwError(() => problem(404)));
      api.listAliasGroups.mockReturnValue(of([]));

      const outcome = await store.deleteGroup('g-4');

      expect(outcome).toBe('alreadyGone');
      expect(status.message()).toBe('The alias group Cloud was already deleted.');
      expect(store.groups()).toEqual([]);
    });

    it('keeps the dialog usable with an error on a network failure, and can forget it', async () => {
      api.deleteAliasGroup.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));

      const outcome = await store.deleteGroup('g-4');

      expect(outcome).toBe('failed');
      expect(store.deleteError()).toBe('Could not delete the alias group Cloud. Try again.');
      expect(store.isDeleting()).toBe(false);

      store.clearDeleteError();

      expect(store.deleteError()).toBeNull();
    });

    it('treats an unknown group as already gone without calling the API', async () => {
      const outcome = await store.deleteGroup('missing');

      expect(outcome).toBe('alreadyGone');
      expect(api.deleteAliasGroup).not.toHaveBeenCalled();
    });
  });
});
