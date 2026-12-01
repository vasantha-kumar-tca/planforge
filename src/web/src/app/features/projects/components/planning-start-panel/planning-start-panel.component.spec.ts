import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { PlanningStartPanelComponent } from './planning-start-panel.component';

describe('PlanningStartPanelComponent', () => {
  async function render(
    inputs: { hasReadyDocuments: boolean; busy?: boolean; error?: string | null } = {
      hasReadyDocuments: true,
    },
  ): Promise<ComponentFixture<PlanningStartPanelComponent>> {
    const fixture = TestBed.createComponent(PlanningStartPanelComponent);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function startButton(fixture: ComponentFixture<unknown>): HTMLButtonElement {
    return requireElement(fixture.nativeElement as HTMLElement, 'button', HTMLButtonElement);
  }

  it('offers Start planning under the empty-state heading', async () => {
    const fixture = await render();

    const root = fixture.nativeElement as HTMLElement;
    expect(requireElement(root, 'h3', HTMLHeadingElement).textContent).toBe('No planning run yet');
    expect(startButton(fixture).textContent).toContain('Start planning');
  });

  it('asks to start when the button is pressed', async () => {
    const fixture = await render();
    let requested = 0;
    fixture.componentInstance.startRequested.subscribe(() => requested++);

    startButton(fixture).click();

    expect(requested).toBe(1);
  });

  it('keeps Start planning active and explains the missing document in a hint', async () => {
    const fixture = await render({ hasReadyDocuments: false });
    let requested = 0;
    fixture.componentInstance.startRequested.subscribe(() => requested++);

    const button = startButton(fixture);
    button.click();

    const hint = requireElement(fixture.nativeElement as HTMLElement, '.hint', HTMLElement);
    expect(hint.textContent).toContain('at least one ready document');
    expect(button.getAttribute('aria-describedby')).toBe(hint.id);
    expect(button.getAttribute('aria-disabled')).toBeNull();
    expect(requested).toBe(1);
  });

  it('shows Starting while busy', async () => {
    const fixture = await render({ hasReadyDocuments: true, busy: true });

    expect(startButton(fixture).textContent).toContain('Starting…');
  });

  it('shows the error as an alert', async () => {
    const fixture = await render({ hasReadyDocuments: true, error: 'Could not start planning.' });

    const alert = requireElement(
      fixture.nativeElement as HTMLElement,
      '[role="alert"]',
      HTMLElement,
    );
    expect(alert.textContent).toContain('Could not start planning.');
    expect(startButton(fixture).getAttribute('aria-describedby')).toBe(alert.id);
  });
});
