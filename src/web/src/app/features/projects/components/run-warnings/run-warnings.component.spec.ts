import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type PlanningWarning } from '../../models/planning.model';
import { planningWarning } from '../../testing/planning.testing';
import { RunWarningsComponent } from './run-warnings.component';

describe('RunWarningsComponent', () => {
  async function render(warnings: readonly PlanningWarning[]): Promise<HTMLElement> {
    const fixture: ComponentFixture<RunWarningsComponent> =
      TestBed.createComponent(RunWarningsComponent);
    fixture.componentRef.setInput('warnings', warnings);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('draws nothing when there are no warnings', async () => {
    const root = await render([]);

    expect(root.querySelector('ul')).toBeNull();
  });

  it('lists each warning with a hidden "Warning:" prefix and its message', async () => {
    const root = await render([
      planningWarning(),
      planningWarning({
        stage: 'ReviewingRisks',
        message: 'Risk review ran without documentation.',
      }),
    ]);

    const list = root.querySelector('ul');
    expect(list?.getAttribute('aria-label')).toBe('Run warnings');
    const items = Array.from(root.querySelectorAll('li'));
    expect(items).toHaveLength(2);
    expect(items[0].querySelector('.visually-hidden')?.textContent).toBe('Warning: ');
    expect(items[1].textContent).toContain('Risk review ran without documentation.');
  });

  it('is not an alert, because the run panel already announces the change', async () => {
    const root = await render([planningWarning()]);

    expect(root.querySelector('[role="alert"]')).toBeNull();
    expect(root.querySelector('rm-icon')?.getAttribute('aria-hidden')).not.toBe('false');
  });
});
