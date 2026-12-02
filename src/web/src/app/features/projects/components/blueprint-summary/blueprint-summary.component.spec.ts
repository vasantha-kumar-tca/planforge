import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { databaseChoice, techChoice } from '../../testing/planning.testing';
import { BlueprintSummaryComponent } from './blueprint-summary.component';

describe('BlueprintSummaryComponent', () => {
  async function render(
    inputs: { approvedAt?: string | null } = {},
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

  it('says the run was approved before task planning and offers a new one', async () => {
    const fixture = await render();

    expect(root(fixture).textContent).toContain(
      'This run was approved before task planning was available. Start a new run to get tasks.',
    );
    expect(root(fixture).textContent).toContain('A new run analyses your documents again.');
  });

  it('shows when it was approved', async () => {
    const fixture = await render({ approvedAt: '2026-03-05T14:30:00' });

    expect(root(fixture).textContent).toContain('Approved 5 Mar 2026, 14:30');
  });

  it('describes Start new run by its hint, and by the start error only while there is one', async () => {
    const fixture = await render();
    const start = (): HTMLButtonElement =>
      requireElement(root(fixture), '.actions button', HTMLButtonElement);

    expect(start().getAttribute('aria-describedby')).toBe('blueprint-start-hint');

    fixture.componentRef.setInput('startError', 'Add a ready document first.');
    await fixture.whenStable();

    expect(start().getAttribute('aria-describedby')).toBe(
      'blueprint-start-hint blueprint-start-error',
    );

    fixture.componentRef.setInput('startError', null);
    await fixture.whenStable();

    expect(start().getAttribute('aria-describedby')).toBe('blueprint-start-hint');
  });

  it('takes focus on its heading when asked', async () => {
    const fixture = await render();
    document.body.append(root(fixture));

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'h3', HTMLElement));
    root(fixture).remove();
  });

  it('asks to start a new run', async () => {
    const fixture = await render();
    let requested = 0;
    fixture.componentInstance.startNewRequested.subscribe(() => requested++);

    requireElement(root(fixture), '.actions button', HTMLButtonElement).click();

    expect(requested).toBe(1);
  });
});
