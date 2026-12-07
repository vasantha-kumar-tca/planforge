import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { MEMBER_ANNA } from '../../testing/plan-hierarchy.testing';
import { memberHours, versionComparison } from '../../testing/plan-version.testing';
import { PlanVersionComparisonComponent } from './plan-version-comparison.component';

describe('PlanVersionComparisonComponent', () => {
  let fixture: ComponentFixture<PlanVersionComparisonComponent>;
  let root: HTMLElement;
  let retries: number;

  async function render(inputs: Record<string, unknown>): Promise<void> {
    fixture = TestBed.createComponent(PlanVersionComparisonComponent);
    fixture.componentRef.setInput('open', true);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    retries = 0;
    fixture.componentInstance.retryRequested.subscribe(() => retries++);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('titles the dialog with both version numbers', async () => {
    await render({ state: 'ready', comparison: versionComparison() });

    expect(root.querySelector('h2')?.textContent.trim()).toBe('Version 1 → version 3');
  });

  it('shows changed tasks, hours per person with signs, and risks added and removed', async () => {
    await render({ state: 'ready', comparison: versionComparison() });

    const text = root.textContent;
    expect(text).toContain('T14');
    expect(text).toContain('Asha Rao');
    expect(text).toContain('−40 h');
    expect(text).toContain('+56 h');
    expect(text).toContain('Overloaded: Ben Ortiz');
    expect(text).toContain('Unassignable: T21 Search index');
  });

  it('names a removed person "Former member" with the old hours', async () => {
    const comparison = versionComparison({
      members: [memberHours({ memberId: MEMBER_ANNA, memberName: null })],
    });

    await render({ state: 'ready', comparison });

    expect(root.querySelector('tbody th')?.textContent.trim()).toBe('Former member');
    expect(root.querySelector('tbody')?.textContent).toContain('250 h');
  });

  it('says "No changes." in each empty section', async () => {
    const comparison = versionComparison({
      tasks: [],
      members: [],
      risksAdded: [],
      risksRemoved: [],
    });

    await render({ state: 'ready', comparison });

    expect(root.querySelectorAll('.none')).toHaveLength(3);
    expect(root.querySelector('.none')?.textContent.trim()).toBe('No changes.');
  });

  it('shows skeleton rows while loading', async () => {
    await render({ state: 'loading', comparison: null });

    expect(root.querySelector('rm-skeleton-rows')).not.toBeNull();
  });

  it('shows the error with a retry when the comparison failed', async () => {
    await render({ state: 'failed', comparison: null, error: 'Something went wrong.' });

    expect(root.textContent).toContain('Something went wrong.');
    root.querySelector<HTMLButtonElement>('rm-error-state button')?.click();
    expect(retries).toBe(1);
  });
});
