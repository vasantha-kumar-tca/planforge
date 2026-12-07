import { type PlanRisks } from '../models/risk.model';
import { notRequestedRisks, readyRisks } from '../testing/risk.testing';
import { type RiskTaskTitles, toRiskRows } from './risk-view';

const TITLES: RiskTaskTitles = new Map([
  ['T2', 'Build the API'],
  ['T3', 'Design the dashboard'],
]);

function rowsOf(risks: PlanRisks, titles: RiskTaskTitles = TITLES): ReturnType<typeof toRiskRows> {
  return toRiskRows(risks, titles);
}

describe('toRiskRows', () => {
  it('words an unassignable task with its skill and the reason', () => {
    const [row] = rowsOf(notRequestedRisks()).unassignable;

    expect(row.task.label).toBe('T3 Design the dashboard');
    expect(row.skillText).toBe('Angular, level 4');
    expect(row.reasonText).toBe('No qualified person in the pool');
    expect(row.noRecommendation).toBe(true);
  });

  it('keeps the recommendation the server gave', () => {
    const [row] = rowsOf(readyRisks()).unassignable;

    expect(row.recommendation).toBe('Hire');
    expect(row.noRecommendation).toBe(false);
  });

  it('gives a pin-caused task the pin hint and no recommendation to wait for', () => {
    const row = rowsOf(notRequestedRisks()).unassignable[1];

    expect(row.reasonText).toBe('The pinned person is not qualified');
    expect(row.pinHint).toBe('Change the pin to assign it.');
    expect(row.noRecommendation).toBe(false);
  });

  it('words what the nearest person of an Upskill has', () => {
    const risks = notRequestedRisks();
    const rows = rowsOf({
      ...risks,
      unassignable: [
        {
          ...risks.unassignable[0],
          recommendation: 'Upskill',
          nearestMember: {
            memberId: 'm1',
            memberName: 'Ben Cole',
            currentProficiency: 2,
            freeHours: 64,
          },
        },
      ],
    });

    expect(rows.unassignable[0].upskill?.text).toBe('has Angular 2 and 64 h free');
  });

  it('leaves the percentage out of the hours when the API has none', () => {
    const risks = notRequestedRisks();
    const rows = rowsOf({
      ...risks,
      overloaded: [{ ...risks.overloaded[0], utilisationPercent: null }],
    });

    expect(rowsOf(risks).overloaded[0].hoursText).toBe('250 of 256 h · 97.7 %');
    expect(rows.overloaded[0].hoursText).toBe('250 of 256 h');
  });

  it('words a bottleneck by its cause, singular and plural', () => {
    const risks = notRequestedRisks();
    const single = rowsOf(risks).bottlenecks[0];
    const overloaded = rowsOf({
      ...risks,
      bottlenecks: [{ ...risks.bottlenecks[0], cause: 'OverloadedAssignee' }],
    }).bottlenecks[0];

    expect([single.blocksText, single.causePrefix, single.causeSuffix]).toEqual([
      'Blocks 3 tasks',
      'Only ',
      ' can do it',
    ]);
    expect([overloaded.causePrefix, overloaded.causeSuffix]).toEqual(['', ' is overloaded']);
  });

  describe('the task disclosure', () => {
    it('offers a toggle "2 tasks" for a bus factor of two tasks', () => {
      const row = rowsOf(notRequestedRisks()).busFactor[0];

      expect(row.disclosure?.toggleText).toBe('2 tasks');
      expect(row.disclosure?.findingId).toBe('R4');
      expect(row.disclosure?.tasks.map((task) => task.label)).toEqual([
        'T1 Set up the database',
        'T2 Build the API',
      ]);
    });

    it('offers no toggle for a bus factor of one task, which shows inline', () => {
      const risks = notRequestedRisks();
      const row = rowsOf({
        ...risks,
        busFactor: [{ ...risks.busFactor[0], tasks: [risks.busFactor[0].tasks[0]] }],
      }).busFactor[0];

      expect(row.disclosure).toBeNull();
      expect(row.tasks.map((task) => task.label)).toEqual(['T1 Set up the database']);
    });

    it('lists the dependants of a bottleneck with the titles of the plan, and the ID alone when unmatched', () => {
      const row = rowsOf(notRequestedRisks()).bottlenecks[0];

      expect(row.disclosure?.toggleText).toBe('Blocks 3 tasks');
      expect(row.disclosure?.tasks.map((task) => task.label)).toEqual([
        'T2 Build the API',
        'T3 Design the dashboard',
        'T4',
      ]);
    });

    it('gives each toggle a name that starts with its visible text and names the finding', () => {
      const rows = rowsOf(notRequestedRisks());

      expect(rows.busFactor[0].disclosure?.accessibleName).toBe(
        '2 tasks needing React, only Ben Cole',
      );
      expect(rows.bottlenecks[0].disclosure?.accessibleName).toBe(
        'Blocks 3 tasks after T1 Set up the database',
      );
    });

    it('counts the blocked tasks from the ID list, not from the API count', () => {
      const risks = notRequestedRisks();
      const row = rowsOf({
        ...risks,
        bottlenecks: [{ ...risks.bottlenecks[0], dependantCount: 9 }],
      }).bottlenecks[0];

      expect(row.blocksText).toBe('Blocks 3 tasks');
    });

    it('offers no toggle for a bottleneck of one dependant and keeps "Blocks 1 task"', () => {
      const risks = notRequestedRisks();
      const row = rowsOf({
        ...risks,
        bottlenecks: [{ ...risks.bottlenecks[0], dependantCount: 1, dependantTaskIds: ['T2'] }],
      }).bottlenecks[0];

      expect(row.disclosure).toBeNull();
      expect(row.blocksText).toBe('Blocks 1 task');
      expect(row.dependants.map((task) => task.label)).toEqual(['T2 Build the API']);
    });
  });
});
