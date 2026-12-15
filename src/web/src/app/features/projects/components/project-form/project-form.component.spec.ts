import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type Mock } from 'vitest';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { rules } from '../../testing/projects.testing';
import { ProjectFormComponent } from './project-form.component';

describe('ProjectFormComponent', () => {
  interface Rendered {
    readonly fixture: ComponentFixture<ProjectFormComponent>;
    readonly root: HTMLElement;
    readonly submitted: Mock;
    readonly cancelled: Mock;
    readonly fieldEdited: Mock;
  }

  async function render(inputs: Record<string, unknown> = {}): Promise<Rendered> {
    const fixture = TestBed.createComponent(ProjectFormComponent);
    fixture.componentRef.setInput('mode', 'create');
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    const submitted = vi.fn();
    const cancelled = vi.fn();
    const fieldEdited = vi.fn();
    fixture.componentInstance.submitted.subscribe(submitted);
    fixture.componentInstance.cancelled.subscribe(cancelled);
    fixture.componentInstance.fieldEdited.subscribe(fieldEdited);
    const root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
    return { fixture, root, submitted, cancelled, fieldEdited };
  }

  function input(root: HTMLElement, label: string): HTMLInputElement {
    const labels = Array.from(root.querySelectorAll('label'));
    const match = labels.find((candidate) => candidate.textContent.includes(label));
    return requireElement(root, `#${match?.htmlFor ?? 'missing'}`, HTMLInputElement);
  }

  function type(root: HTMLElement, label: string, value: string): void {
    const field = input(root, label);
    field.value = value;
    field.dispatchEvent(new Event('input'));
  }

  function save(root: HTMLElement): void {
    requireElement(root, 'button[type="submit"]', HTMLButtonElement).click();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('titles the dialog and focuses the name when creating', async () => {
    const { root } = await render();

    expect(root.querySelector('h2')?.textContent).toContain('Create project');
    expect(document.activeElement).toBe(input(root, 'Name'));
  });

  it('starts from the project and says Save when editing', async () => {
    const { root } = await render({
      mode: 'edit',
      project: { name: 'Payments revamp', durationWeeks: 12 },
    });

    expect(root.querySelector('h2')?.textContent).toContain('Edit Payments revamp');
    expect(input(root, 'Name').value).toBe('Payments revamp');
    expect(input(root, 'Duration').value).toBe('12');
    expect(requireElement(root, 'button[type="submit"]', HTMLButtonElement).textContent).toContain(
      'Save',
    );
  });

  it('hints the limits the API sent', async () => {
    const { root } = await render({ rules });

    expect(root.textContent).toContain('At most 120 characters.');
    expect(root.textContent).toContain('Whole weeks from 1 to 520, for example 12.');
  });

  it('leaves the limits out when they are unknown', async () => {
    const { root } = await render();

    expect(root.textContent).not.toContain('At most');
    expect(root.textContent).toContain('Whole weeks, for example 12.');
  });

  it('submits a draft with the duration as a number', async () => {
    const { fixture, root, submitted } = await render();

    type(root, 'Name', 'Payments');
    type(root, 'Duration', '12');
    await fixture.whenStable();
    save(root);

    expect(submitted).toHaveBeenCalledWith({ name: 'Payments', durationWeeks: 12 });
  });

  it('opens a new project at one week, before and after the rules arrive', async () => {
    const { fixture, root } = await render();
    expect(input(root, 'Duration').value).toBe('1');

    fixture.componentRef.setInput('rules', rules);
    await fixture.whenStable();

    expect(input(root, 'Duration').value).toBe('1');
  });

  it('keeps what the user typed when the rules arrive', async () => {
    const { fixture, root } = await render();
    type(root, 'Duration', '8');

    fixture.componentRef.setInput('rules', rules);
    await fixture.whenStable();

    expect(input(root, 'Duration').value).toBe('8');
  });

  it('disables the decrease button at one week before the rules arrive', async () => {
    const { root } = await render();

    const decrease = requireElement(
      root,
      'button[aria-label^="Decrease duration"]',
      HTMLButtonElement,
    );
    const increase = requireElement(
      root,
      'button[aria-label^="Increase duration"]',
      HTMLButtonElement,
    );

    expect(decrease.disabled).toBe(true);
    expect(increase.disabled).toBe(false);
  });

  it('steps the duration up from the default with the increase button', async () => {
    const { fixture, root } = await render();

    requireElement(root, 'button[aria-label^="Increase duration"]', HTMLButtonElement).click();
    await fixture.whenStable();

    expect(input(root, 'Duration').value).toBe('2');
  });

  it('submits an empty duration as null and lets the API report it', async () => {
    const { fixture, root, submitted } = await render();

    type(root, 'Name', 'Payments');
    type(root, 'Duration', '');
    await fixture.whenStable();
    save(root);

    expect(submitted).toHaveBeenCalledWith({ name: 'Payments', durationWeeks: null });
  });

  it('stops a duration that is not a whole number and shows why in the summary', async () => {
    const { fixture, root, submitted } = await render();
    type(root, 'Duration', '1.5');
    await fixture.whenStable();

    save(root);
    await fixture.whenStable();

    expect(submitted).not.toHaveBeenCalled();
    expect(root.textContent).toContain('The project was not saved');
    expect(root.textContent).toContain('Enter the duration as a whole number of weeks');
  });

  it('shows the API messages under their fields and in the summary after a failed save', async () => {
    const { fixture, root } = await render({ saving: true });

    fixture.componentRef.setInput('fieldErrors', { name: ['Name is taken.'] });
    fixture.componentRef.setInput('saving', false);
    await fixture.whenStable();

    expect(root.textContent.match(/Name is taken\./g)).toHaveLength(2);
  });

  it('shows a form-level message in the summary', async () => {
    const { fixture, root } = await render({ saving: true });

    fixture.componentRef.setInput('formError', 'Could not reach the server.');
    fixture.componentRef.setInput('saving', false);
    await fixture.whenStable();

    expect(root.textContent).toContain('Could not reach the server.');
  });

  it('tells the page which field was edited once it had an API error', async () => {
    const { fixture, root, fieldEdited } = await render({ fieldErrors: { name: ['Taken.'] } });

    type(root, 'Name', 'Other');
    await fixture.whenStable();

    expect(fieldEdited).toHaveBeenCalledWith('name');
  });

  it('shows the busy label and ignores Cancel while saving', async () => {
    const { root, cancelled } = await render({ saving: true });

    const [cancel] = Array.from(root.querySelectorAll<HTMLButtonElement>('footer button'));
    cancel.click();

    expect(root.textContent).toContain('Creating…');
    expect(cancelled).not.toHaveBeenCalled();
  });

  it('asks to close when Cancel is pressed', async () => {
    const { root, cancelled } = await render();

    const [cancel] = Array.from(root.querySelectorAll<HTMLButtonElement>('footer button'));
    cancel.click();

    expect(cancelled).toHaveBeenCalledOnce();
  });

  it('replaces the form with a message and Close when the project is gone', async () => {
    const { root, cancelled } = await render({ mode: 'edit', projectGone: true });

    expect(root.textContent).toContain('This project no longer exists');
    expect(root.querySelector('form')).toBeNull();
    const close = requireElement(root, 'footer button', HTMLButtonElement);
    expect(close.textContent).toContain('Close');
    close.click();
    expect(cancelled).toHaveBeenCalledOnce();
  });
});
