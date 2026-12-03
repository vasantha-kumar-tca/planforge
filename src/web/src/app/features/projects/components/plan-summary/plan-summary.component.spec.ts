import { TestBed } from '@angular/core/testing';
import { type PlanTotals } from '../../models/plan.model';
import { planTotals } from '../../testing/plan-hierarchy.testing';
import { PlanSummaryComponent, type TaskMatch } from './plan-summary.component';

const totals = planTotals({ skillGapHours: 0, skillGapTaskCount: 0 });

interface Inputs {
  readonly totals?: PlanTotals;
  readonly showing?: TaskMatch | null;
  readonly compact?: boolean;
  readonly reloading?: boolean;
}

describe('PlanSummaryComponent', () => {
  async function render(inputs: Inputs = {}): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(PlanSummaryComponent);
    fixture.componentRef.setInput('totals', inputs.totals ?? totals);
    for (const [name, value] of Object.entries(inputs).filter(([name]) => name !== 'totals')) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function texts(root: HTMLElement): string[] {
    return Array.from(root.querySelectorAll('li')).map((item) => item.textContent.trim());
  }

  it('counts epics, stories, tasks and the estimated hours, without gap items when none', async () => {
    expect(texts(await render())).toEqual(['2 epics', '3 stories', '3 tasks', '46 h estimated']);
  });

  it('uses the singular for one of each', async () => {
    const root = await render({
      totals: { ...totals, epicCount: 1, storyCount: 1, taskCount: 1, skillGapTaskCount: 1 },
    });

    expect(texts(root)).toEqual(['1 epic', '1 story', '1 task', '1 skill gap', '46 h estimated']);
  });

  it('flags unassigned tasks and skill gaps as separate gap items', async () => {
    const root = await render({
      totals: { ...totals, unassignedTaskCount: 1, skillGapTaskCount: 2 },
    });

    expect(texts(root)).toEqual([
      '2 epics',
      '3 stories',
      '3 tasks',
      '1 unassigned',
      '2 skill gaps',
      '46 h estimated',
    ]);
    expect(root.querySelectorAll('.gap')).toHaveLength(2);
  });

  it('drops the epic and story counts when compact', async () => {
    expect(texts(await render({ compact: true }))).toEqual(['3 tasks', '46 h estimated']);
  });

  it('adds "Showing n of m tasks" while filters are on, next to the whole-plan totals', async () => {
    const root = await render({ showing: { matched: 1, total: 3 } });

    expect(texts(root)).toContain('3 tasks');
    expect(texts(root).at(-1)).toBe('Showing 1 of 3 tasks');
  });

  it('says when the plan is being updated', async () => {
    expect(texts(await render({ reloading: true }))).toContain('Updating the plan…');
  });
});
