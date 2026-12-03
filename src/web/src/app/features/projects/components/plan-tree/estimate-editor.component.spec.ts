import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { toTaskRows } from '../../data-access/task-row-view';
import { planVersion } from '../../testing/planning.testing';
import { EstimateEditorComponent } from './estimate-editor.component';

describe('EstimateEditorComponent', () => {
  let fixture: ComponentFixture<EstimateEditorComponent>;
  let root: HTMLElement;
  let saved: number[];
  let cancelled: number;

  async function render(inputs: { saving?: boolean; fieldError?: string } = {}): Promise<void> {
    fixture = TestBed.createComponent(EstimateEditorComponent);
    fixture.componentRef.setInput('task', toTaskRows(planVersion().tasks)[1]);
    fixture.componentRef.setInput('maxTaskHours', 80);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    saved = [];
    cancelled = 0;
    fixture.componentInstance.saved.subscribe((hours) => saved.push(hours));
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  function field(): HTMLInputElement {
    return requireElement(root, '#hours-field', HTMLInputElement);
  }

  function type(value: string): void {
    field().value = value;
    field().dispatchEvent(new Event('input'));
  }

  function press(key: string): void {
    field().dispatchEvent(new KeyboardEvent('keydown', { key }));
  }

  it('opens with the current estimate selected and the limit in its hint', async () => {
    await render();

    expect(field().value).toBe('20');
    expect(document.activeElement).toBe(field());
    expect(field().getAttribute('aria-describedby')).toBe('hours-hint');
    expect(requireElement(root, '#hours-hint', HTMLElement).textContent).toBe(
      'Enter hours above 0, up to 80.',
    );
  });

  it('saves the typed hours with the button and with Enter', async () => {
    await render();

    type('24');
    requireElement(root, '[aria-label="Save estimate for T2"]', HTMLButtonElement).click();
    press('Enter');

    expect(saved).toEqual([24, 24]);
  });

  it('keeps a value it cannot read, says why and keeps focus in the field', async () => {
    await render();

    type('abc');
    press('Enter');
    await fixture.whenStable();

    expect(saved).toEqual([]);
    expect(field().getAttribute('aria-invalid')).toBe('true');
    expect(field().getAttribute('aria-describedby')).toBe('hours-hint hours-error');
    expect(requireElement(root, '#hours-error', HTMLElement).textContent).toContain('Error: ');
    expect(document.activeElement).toBe(field());
  });

  it('shows the message of the API under the field', async () => {
    await render({ fieldError: 'Hours must be above 0 and at most 80.' });

    expect(requireElement(root, '#hours-error', HTMLElement).textContent).toContain(
      'Hours must be above 0 and at most 80.',
    );
  });

  it('cancels with Escape and with the button', async () => {
    await render();

    press('Escape');
    requireElement(root, '[aria-label="Cancel editing T2"]', HTMLButtonElement).click();

    expect(cancelled).toBe(2);
  });

  it('ignores Enter and Escape while saving and says it is saving', async () => {
    await render({ saving: true });

    press('Enter');
    press('Escape');

    expect(saved).toEqual([]);
    expect(cancelled).toBe(0);
    expect(field().readOnly).toBe(true);
    expect(root.textContent).toContain('Saving…');
  });
});
