import { TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type MemberUtilisation } from '../../models/plan.model';
import { memberUtilisation, planVersion } from '../../testing/planning.testing';
import { UtilisationSummaryComponent } from './utilisation-summary.component';

describe('UtilisationSummaryComponent', () => {
  async function render(
    members: readonly MemberUtilisation[] = planVersion().members,
  ): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(UtilisationSummaryComponent);
    fixture.componentRef.setInput('members', members);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows each person with the numbers the API computed', async () => {
    const root = await render();

    const first = root.querySelectorAll('.member')[0];
    expect(first.querySelector('h5')?.textContent).toBe('Anna Berg');
    expect(first.textContent).toContain('Weekly 40 h');
    expect(first.textContent).toContain('Leave 8 h');
    expect(first.textContent).toContain('Available 72 h');
    expect(first.textContent).toContain('Assigned 36 of 72 h');
    expect(first.textContent).toContain('50%');
  });

  it('gives the bar an accessible name that includes the person', async () => {
    const root = await render();

    const bar = requireElement(root, 'progress', HTMLProgressElement);
    expect(bar.getAttribute('aria-label')).toBe('Anna Berg utilisation');
    expect(bar.value).toBe(36);
    expect(bar.max).toBe(72);
  });

  it('shows "No available hours" and no bar for a person with no available hours', async () => {
    const root = await render();

    const second = root.querySelectorAll('.member')[1];
    expect(second.textContent).toContain('No available hours');
    expect(second.querySelector('progress')).toBeNull();
  });

  it('calls a deleted person a former member', async () => {
    const root = await render([memberUtilisation({ memberName: null })]);

    expect(root.querySelector('h5')?.textContent).toBe('Former member');
  });

  it('says so when the pool is empty', async () => {
    const root = await render([]);

    expect(root.textContent).toContain('No people in the resource pool.');
    expect(root.querySelector('.member')).toBeNull();
  });
});
