import { focusKeyAfterLosingTask, selectionOf } from './plan-selection';

describe('selectionOf', () => {
  it.each([null, '', '  '])('has no selection for the key %j', (key) => {
    expect(selectionOf(key, new Map(), new Map(), new Map())).toBeNull();
  });
});

describe('focusKeyAfterLosingTask', () => {
  const task = { storyId: 'S1', epicId: 'E1' };

  it('prefers the story, then the epic, then the first row that is still shown', () => {
    expect(focusKeyAfterLosingTask(task, ['E1', 'S1', 'T9'])).toBe('S1');
    expect(focusKeyAfterLosingTask(task, ['E1', 'T9'])).toBe('E1');
    expect(focusKeyAfterLosingTask(task, ['E2', 'T9'])).toBe('E2');
  });

  it('has no row to focus when nothing is shown', () => {
    expect(focusKeyAfterLosingTask(task, [])).toBeNull();
    expect(focusKeyAfterLosingTask(undefined, [])).toBeNull();
  });
});
