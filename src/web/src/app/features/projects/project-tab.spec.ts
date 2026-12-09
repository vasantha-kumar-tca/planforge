import { PROJECT_TABS, activeTabOf, defaultTabFor } from './project-tab';

describe('project tabs', () => {
  it('lists documents, blueprint and plan in that order', () => {
    expect(PROJECT_TABS).toEqual(['documents', 'blueprint', 'plan']);
  });

  it.each([
    ['AwaitingBlueprintReview', 'blueprint'],
    ['PlanReady', 'plan'],
    ['Running', 'documents'],
    ['Failed', 'documents'],
    ['NeedsClarification', 'documents'],
    [null, 'documents'],
  ] as const)('opens %s on the %s tab', (status, tab) => {
    expect(defaultTabFor(status)).toBe(tab);
  });

  it.each([
    ['/projects/1/blueprint', 'blueprint'],
    ['/projects/1/plan?x=1#top', 'plan'],
    ['/projects/1/documents/', 'documents'],
    ['/projects/1', null],
    ['', null],
  ] as const)('reads the tab of %s as %s', (url, tab) => {
    expect(activeTabOf(url)).toBe(tab);
  });
});
