import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { databaseChoice, techChoice } from '../../testing/planning.testing';
import { BlueprintSummaryComponent } from './blueprint-summary.component';

describe('BlueprintSummaryComponent', () => {
  async function render(
    inputs: { approvedAt?: string | null; takeFocus?: boolean } = {},
  ): Promise<ComponentFixture<BlueprintSummaryComponent>> {
    const fixture = TestBed.createComponent(BlueprintSummaryComponent);
    fixture.componentRef.setInput('choices', [techChoice(), databaseChoice()]);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('labels the list of approved choices', async () => {
    const fixture = await render();

    expect(
      requireElement(root(fixture), 'ul.choices', HTMLElement).getAttribute('aria-label'),
    ).toBe('Approved technology choices');
  });

  it('shows the approved blueprint read-only, in the API order', async () => {
    const fixture = await render();

    expect(requireElement(root(fixture), 'h3', HTMLElement).textContent).toBe('Blueprint approved');
    expect(Array.from(root(fixture).querySelectorAll('h4')).map((h) => h.textContent)).toEqual([
      'Hosting',
      'Database',
    ]);
    const buttons = Array.from(root(fixture).querySelectorAll('button')).map((b) =>
      b.textContent.trim(),
    );
    expect(buttons).toEqual(['Start new run']);
  });

  it('says that task breakdown is not available yet', async () => {
    const fixture = await render();

    expect(root(fixture).textContent).toContain(
      'Task breakdown comes next. It is not available yet.',
    );
  });

  it('shows when it was approved', async () => {
    const fixture = await render({ approvedAt: '2026-03-05T14:30:00' });

    expect(root(fixture).textContent).toContain('Approved 5 Mar 2026, 14:30');
  });

  it('asks to start a new run', async () => {
    const fixture = await render();
    let requested = 0;
    fixture.componentInstance.startNewRequested.subscribe(() => requested++);

    requireElement(root(fixture), '.actions button', HTMLButtonElement).click();

    expect(requested).toBe(1);
  });

  it('takes focus only when told to', async () => {
    const quiet = await render();
    expect(document.activeElement).not.toBe(requireElement(root(quiet), 'h3', HTMLElement));

    const focused = await render({ takeFocus: true });

    expect(document.activeElement).toBe(requireElement(root(focused), 'h3', HTMLElement));
  });
});
