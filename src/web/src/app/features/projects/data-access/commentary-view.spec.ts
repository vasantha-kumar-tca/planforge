import { type PlanTask } from '../models/plan.model';
import { allocationSuggestion, planTask, readyCommentary } from '../testing/planning.testing';
import { toRejectedViews, toSuggestionViews, toTaskCommentary } from './commentary-view';

const TASKS: ReadonlyMap<string, PlanTask> = new Map([
  ['T1', planTask()],
  ['T2', planTask({ taskId: 'T2', title: 'Build the API' })],
]);

describe('commentary view', () => {
  describe('toSuggestionViews', () => {
    it('is empty without commentary', () => {
      expect(toSuggestionViews(null, { tasks: TASKS, members: [] })).toEqual([]);
    });

    it('words a suggestion and lists the tasks it pins', () => {
      const view = toSuggestionViews(readyCommentary(), { tasks: TASKS, members: [] }).at(0);

      expect(view?.id).toBe('SG1');
      expect(view?.taskIds).toEqual(['T1']);
      expect(view?.changes[0]?.text).toContain('T1 Set up the database');
      expect(view?.changes[0]?.text).toContain('Ben Cole');
      expect(view?.assigns).toContain('T3');
    });

    it('has no move line when no task changes hands', () => {
      const view = toSuggestionViews(
        readyCommentary({ suggestions: [allocationSuggestion({ movedTasks: [] })] }),
        { tasks: TASKS, members: [] },
      ).at(0);

      expect(view?.moves).toBeNull();
    });
  });

  describe('toRejectedViews', () => {
    it('says why the checker refused it, with the matcher text kept apart', () => {
      const view = toRejectedViews(readyCommentary(), TASKS).at(0);

      expect(view?.refusal).toBe(
        'Not applied: a suggested person does not have the skill T2 Build the API needs.',
      );
      expect(view?.suggested).toBe('Ben could take T2 to free Anna.');
    });

    it('says it plainly when the refusal names no task', () => {
      const view = toRejectedViews(
        readyCommentary({
          rejected: [
            {
              reason: 'x',
              rejectionReason: 'WouldUnassignOtherTask',
              affectedTaskId: null,
              pins: [],
            },
          ],
        }),
        TASKS,
      ).at(0);

      expect(view?.refusal).toBe('Not applied: another task would be left without a person.');
    });
  });

  describe('toTaskCommentary', () => {
    it('is loading while the commentary is on its way', () => {
      expect(toTaskCommentary('T1', 'loading', null).state).toBe('loading');
      expect(toTaskCommentary('T1', 'idle', null).state).toBe('loading');
    });

    it('is unavailable when the request failed', () => {
      expect(toTaskCommentary('T1', 'unavailable', null).state).toBe('unavailable');
    });

    it('gives the explanation with the person and says which suggestion names the task', () => {
      const view = toTaskCommentary('T1', 'ready', readyCommentary());

      expect(view).toEqual({
        state: 'ready',
        explanations: ['Anna Berg: Anna knows SQL.'],
        skillGroupingHint: null,
        namedIn: 'Named in suggestion SG1.',
      });
    });

    it('gives the text alone for a task nobody got', () => {
      expect(toTaskCommentary('T3', 'ready', readyCommentary()).explanations).toEqual([
        'Nobody has Angular.',
      ]);
    });

    it('surfaces the skill-grouping note of an unassigned task', () => {
      const commentary = readyCommentary({
        explanations: [
          {
            taskId: 'T3',
            memberId: null,
            memberName: null,
            text: 'Nobody holds Angular.',
            skillGroupingHint:
              'Potential match based on skill grouping: 1 member holds a related skill.',
          },
        ],
      });

      expect(toTaskCommentary('T3', 'ready', commentary).skillGroupingHint).toBe(
        'Potential match based on skill grouping: 1 member holds a related skill.',
      );
    });

    it('has nothing to say about a task without an explanation', () => {
      expect(toTaskCommentary('T2', 'ready', readyCommentary()).state).toBe('none');
    });
  });
});
