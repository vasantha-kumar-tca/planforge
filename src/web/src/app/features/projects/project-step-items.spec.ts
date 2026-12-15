import { planningRun } from './testing/planning.testing';
import { stepNavItemsOf } from './project-step-items';
import { projectStepsOf } from './project-steps';

describe('stepNavItemsOf', () => {
  it('labels each step, links it to the project', () => {
    const items = stepNavItemsOf('p1', projectStepsOf(null, false));

    expect(items.map((item) => [item.label, item.link, item.state])).toEqual([
      ['Requirements', '/projects/p1/documents', 'open'],
      ['Blueprint', '/projects/p1/blueprint', 'locked'],
      ['Plan', '/projects/p1/plan', 'locked'],
    ]);
  });

  it('shows a warning icon only on a warning note', () => {
    const failed = stepNavItemsOf('p1', projectStepsOf(planningRun({ status: 'Failed' }), false));
    const running = stepNavItemsOf('p1', projectStepsOf(planningRun({ status: 'Running' }), false));

    expect(failed.at(0)?.note).toEqual({ text: 'Failed', icon: 'warning' });
    expect(running.at(0)?.note).toEqual({ text: 'Planning…', icon: undefined });
  });
});
