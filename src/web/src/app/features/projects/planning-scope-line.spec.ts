import { planningScopeLine } from './planning-scope-line';

describe('planningScopeLine', () => {
  it('names the entire pool', () => {
    expect(planningScopeLine({ mode: 'EntirePool', teamIds: [], teamNames: [] })).toBe(
      'Scope: Entire pool',
    );
  });

  it('lists the teams of a teams scope in order', () => {
    expect(
      planningScopeLine({
        mode: 'Teams',
        teamIds: ['team-payments', 'team-mobile'],
        teamNames: ['Payments', 'Mobile'],
      }),
    ).toBe('Scope: Teams: Payments, Mobile');
  });

  it('names the best technology scope', () => {
    expect(planningScopeLine({ mode: 'BestTechnology', teamIds: [], teamNames: [] })).toBe(
      'Scope: Best technology',
    );
  });
});
