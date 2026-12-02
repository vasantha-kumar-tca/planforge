import { TestBed } from '@angular/core/testing';
import { type PlanTotals } from '../../models/plan.model';
import { PlanSummaryComponent } from './plan-summary.component';

const totals: PlanTotals = {
  estimatedHours: 40,
  assignedHours: 40,
  unassignedHours: 0,
  unassignedTaskCount: 0,
};

describe('PlanSummaryComponent', () => {
  async function render(
    taskCount: number,
    planTotals: PlanTotals,
    reloading = false,
  ): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(PlanSummaryComponent);
    fixture.componentRef.setInput('taskCount', taskCount);
    fixture.componentRef.setInput('totals', planTotals);
    fixture.componentRef.setInput('reloading', reloading);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function texts(root: HTMLElement): string[] {
    return Array.from(root.querySelectorAll('li')).map((item) => item.textContent.trim());
  }

  it('counts the tasks and the estimated hours, without an unassigned count when all are taken', async () => {
    expect(texts(await render(3, totals))).toEqual(['3 tasks', '40 h estimated']);
  });

  it('says 1 task in the singular', async () => {
    expect(texts(await render(1, totals))[0]).toBe('1 task');
  });

  it('flags unassigned tasks as a gap', async () => {
    const root = await render(3, { ...totals, unassignedTaskCount: 2 });

    expect(texts(root)).toEqual(['3 tasks', '2 unassigned', '40 h estimated']);
    expect(root.querySelectorAll('.gap')).toHaveLength(1);
  });

  it('says when the plan is being updated', async () => {
    expect(texts(await render(3, totals, true))).toContain('Updating the plan…');
  });
});
