import { PROJECT_TABS, PROJECT_TAB_LABELS, activeTabOf } from './project-tab';

describe('project tabs', () => {
  it('lists documents, blueprint and plan in that order', () => {
    expect(PROJECT_TABS).toEqual(['documents', 'blueprint', 'plan']);
  });

  it('calls the documents section Requirements', () => {
    expect(PROJECT_TAB_LABELS).toEqual({
      documents: 'Requirements',
      blueprint: 'Blueprint',
      plan: 'Plan',
    });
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
