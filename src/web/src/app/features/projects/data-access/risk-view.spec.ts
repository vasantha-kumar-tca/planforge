import { notRequestedRisks, readyRisks } from '../testing/risk.testing';
import { toRiskRows } from './risk-view';

describe('toRiskRows', () => {
  it('words an unassignable task with its skill and the reason', () => {
    const [row] = toRiskRows(notRequestedRisks()).unassignable;

    expect(row.task.label).toBe('T3 Design the dashboard');
    expect(row.skillText).toBe('Angular, level 4');
    expect(row.reasonText).toBe('No qualified person in the pool');
    expect(row.noRecommendation).toBe(true);
  });

  it('keeps the recommendation the server gave', () => {
    const [row] = toRiskRows(readyRisks()).unassignable;

    expect(row.recommendation).toBe('Hire');
    expect(row.noRecommendation).toBe(false);
  });

  it('gives a pin-caused task the pin hint and no recommendation to wait for', () => {
    const row = toRiskRows(notRequestedRisks()).unassignable[1];

    expect(row.reasonText).toBe('The pinned person is not qualified');
    expect(row.pinHint).toBe('Change the pin to assign it.');
    expect(row.noRecommendation).toBe(false);
  });

  it('words what the nearest person of an Upskill has', () => {
    const risks = notRequestedRisks();
    const rows = toRiskRows({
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
    const rows = toRiskRows({
      ...risks,
      overloaded: [{ ...risks.overloaded[0], utilisationPercent: null }],
    });

    expect(toRiskRows(risks).overloaded[0].hoursText).toBe('250 of 256 h · 97.7 %');
    expect(rows.overloaded[0].hoursText).toBe('250 of 256 h');
  });

  it('words a bottleneck by its cause, singular and plural', () => {
    const risks = notRequestedRisks();
    const single = toRiskRows(risks).bottlenecks[0];
    const overloaded = toRiskRows({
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
});
