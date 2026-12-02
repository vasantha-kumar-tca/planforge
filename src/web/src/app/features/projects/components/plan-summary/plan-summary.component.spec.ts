import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { planVersion } from '../../testing/planning.testing';
import { PlanSummaryComponent } from './plan-summary.component';

describe('PlanSummaryComponent', () => {
  async function render(
    inputs: Record<string, unknown> = {},
  ): Promise<ComponentFixture<PlanSummaryComponent>> {
    const version = planVersion();
    const fixture = TestBed.createComponent(PlanSummaryComponent);
    fixture.componentRef.setInput('number', version.number);
    fixture.componentRef.setInput('createdAt', version.createdAt);
    fixture.componentRef.setInput('totals', version.totals);
    fixture.componentRef.setInput('tasks', version.tasks);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('shows the version number, its date and the API totals', async () => {
    const fixture = await render();

    expect(requireElement(root(fixture), 'h3', HTMLElement).textContent).toBe('Plan version 1');
    expect(root(fixture).textContent).toContain('Created 5 Mar 2026, 14:30');
    const totals = Array.from(root(fixture).querySelectorAll('ul[aria-label="Totals"] li')).map(
      (item) => item.textContent,
    );
    expect(totals).toEqual(['Estimated 46 h', 'Assigned 36 h', 'Unassigned 10 h (1 task)']);
  });

  it('says how many tasks are unassigned, in words', async () => {
    const fixture = await render({
      totals: {
        estimatedHours: 50,
        assignedHours: 30,
        unassignedHours: 20,
        unassignedTaskCount: 2,
      },
    });

    expect(requireElement(root(fixture), '.notice', HTMLElement).textContent).toContain(
      '2 tasks are unassigned. See the table.',
    );
  });

  it('shows no notice when every task is assigned', async () => {
    const fixture = await render({
      totals: { estimatedHours: 36, assignedHours: 36, unassignedHours: 0, unassignedTaskCount: 0 },
    });

    expect(root(fixture).querySelector('.notice')).toBeNull();
  });

  it('names the edited task, the hours and the version it is based on', async () => {
    const fixture = await render({
      number: 2,
      basedOnVersionNumber: 1,
      estimateChange: { taskId: 'T2', fromHours: 20, toHours: 24 },
    });

    expect(root(fixture).textContent).toContain('Based on version 1.');
    expect(root(fixture).textContent).toContain(
      'Changed the estimate of "Build the API" from 20 h to 24 h.',
    );
  });

  describe('Start new run', () => {
    function startButton(fixture: ComponentFixture<unknown>): HTMLButtonElement {
      return requireElement(root(fixture), 'button', HTMLButtonElement);
    }

    it('is the first tab stop, after the heading, with the hint always visible', async () => {
      const fixture = await render();

      const buttons = root(fixture).querySelectorAll('button');
      expect(buttons).toHaveLength(1);
      expect(buttons[0].textContent.trim()).toBe('Start new run');
      expect(
        requireElement(root(fixture), 'h3', HTMLElement).compareDocumentPosition(buttons[0]) &
          Node.DOCUMENT_POSITION_FOLLOWING,
      ).toBeTruthy();
      expect(requireElement(root(fixture), '#plan-start-hint', HTMLElement).textContent).toBe(
        'A new run analyses your documents again.',
      );
      expect(startButton(fixture).getAttribute('aria-describedby')).toBe('plan-start-hint');
    });

    it('asks for a new run when pressed', async () => {
      const fixture = await render();
      let requested = 0;
      fixture.componentInstance.startNewRequested.subscribe(() => requested++);

      startButton(fixture).click();

      expect(requested).toBe(1);
    });

    it('is busy and ignores presses while the start is in flight', async () => {
      const fixture = await render({ busy: true });
      let requested = 0;
      fixture.componentInstance.startNewRequested.subscribe(() => requested++);

      startButton(fixture).click();

      expect(startButton(fixture).textContent).toContain('Starting…');
      expect(startButton(fixture).getAttribute('aria-disabled')).toBe('true');
      expect(requested).toBe(0);
    });

    it('is described by the start error as well as the hint', async () => {
      const fixture = await render({ startError: 'Could not start planning. Try again.' });

      expect(startButton(fixture).getAttribute('aria-describedby')).toBe(
        'plan-start-hint plan-start-error',
      );
    });
  });

  describe('while the plan reloads', () => {
    it('shows the text cue and makes Start new run unavailable, without dimming', async () => {
      const fixture = await render({ reloading: true });
      let requested = 0;
      fixture.componentInstance.startNewRequested.subscribe(() => requested++);

      const button = requireElement(root(fixture), 'button', HTMLButtonElement);
      button.click();

      expect(requireElement(root(fixture), '.cue', HTMLElement).textContent).toBe(
        'Updating the plan…',
      );
      expect(button.getAttribute('aria-disabled')).toBe('true');
      expect(requested).toBe(0);
    });

    it('shows no cue otherwise', async () => {
      const fixture = await render();

      expect(root(fixture).textContent).not.toContain('Updating the plan…');
    });
  });

  it('moves focus to the heading on request', async () => {
    const fixture = await render();

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'h3', HTMLElement));
  });
});
