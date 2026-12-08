import { externalCall } from '../testing/planning.testing';
import { applyExternalCall, MAX_EXTERNAL_CALLS, parseExternalCall } from './external-call';

describe('parseExternalCall', () => {
  it('reads an external-call payload', () => {
    expect(parseExternalCall(JSON.stringify(externalCall()))).toEqual(externalCall());
  });

  it.each(['not json', '{}', '[]', 'null', JSON.stringify({ ...externalCall(), callNumber: '1' })])(
    'ignores %s',
    (data) => {
      expect(parseExternalCall(data)).toBeNull();
    },
  );
});

describe('applyExternalCall', () => {
  it('adds a new call at the end', () => {
    const first = externalCall({ callNumber: 1 });
    const second = externalCall({ callNumber: 2 });

    expect(applyExternalCall([first], second)).toEqual([first, second]);
  });

  it('replaces the call with the same agent and number in place', () => {
    const running = externalCall({ callNumber: 1 });
    const other = externalCall({ callNumber: 2 });
    const done = externalCall({ callNumber: 1, status: 'Done' });

    expect(applyExternalCall([running, other], done)).toEqual([done, other]);
  });

  it('keeps calls of different agents with the same number apart', () => {
    const architect = externalCall({ callNumber: 1 });
    const reviewer = externalCall({ agentName: 'GapRiskReviewer', callNumber: 1 });

    expect(applyExternalCall([architect], reviewer)).toHaveLength(2);
  });

  it('stops adding calls past the cap', () => {
    const full = Array.from({ length: MAX_EXTERNAL_CALLS }, (_, index) =>
      externalCall({ callNumber: index + 1 }),
    );

    expect(applyExternalCall(full, externalCall({ callNumber: MAX_EXTERNAL_CALLS + 1 }))).toBe(
      full,
    );
  });
});
