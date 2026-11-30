import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type Mock } from 'vitest';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { PasteTextFormComponent } from './paste-text-form.component';

describe('PasteTextFormComponent', () => {
  interface Rendered {
    readonly fixture: ComponentFixture<PasteTextFormComponent>;
    readonly root: HTMLElement;
    readonly submitted: Mock;
    readonly edited: Mock;
  }

  async function render(): Promise<Rendered> {
    const fixture = TestBed.createComponent(PasteTextFormComponent);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    const submitted = vi.fn();
    const edited = vi.fn();
    fixture.componentInstance.submitted.subscribe(submitted);
    fixture.componentInstance.edited.subscribe(edited);
    return { fixture, root, submitted, edited };
  }

  function type(root: HTMLElement, text: string): HTMLTextAreaElement {
    const box = requireElement(root, 'textarea', HTMLTextAreaElement);
    box.value = text;
    box.dispatchEvent(new Event('input'));
    return box;
  }

  function submit(root: HTMLElement): void {
    requireElement(root, 'button[type="submit"]', HTMLButtonElement).click();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('labels the box and says Markdown is welcome', async () => {
    const { root } = await render();

    expect(root.textContent).toContain('Requirements text');
    expect(root.textContent).toContain('Paste plain text or Markdown.');
  });

  it('submits the text exactly as typed', async () => {
    const { fixture, root, submitted } = await render();

    type(root, '  # Scope\n\n- one  ');
    await fixture.whenStable();
    submit(root);

    expect(submitted).toHaveBeenCalledWith('  # Scope\n\n- one  ');
  });

  it('asks for text first when the box is blank and focuses it', async () => {
    const { fixture, root, submitted } = await render();
    type(root, '   ');

    submit(root);
    await fixture.whenStable();

    expect(submitted).not.toHaveBeenCalled();
    expect(root.textContent).toContain('Paste the requirements text first.');
    expect(document.activeElement).toBe(requireElement(root, 'textarea', HTMLTextAreaElement));
  });

  it('removes the blank-text error once the person types', async () => {
    const { fixture, root } = await render();
    submit(root);
    await fixture.whenStable();

    type(root, 'x');
    await fixture.whenStable();

    expect(root.textContent).not.toContain('Paste the requirements text first.');
  });

  it('reports every edit so the page can drop the API message', async () => {
    const { root, edited } = await render();

    type(root, 'x');

    expect(edited).toHaveBeenCalledOnce();
  });

  it('shows the API message under the box', async () => {
    const { fixture, root } = await render();

    fixture.componentRef.setInput('error', 'The text is empty.');
    await fixture.whenStable();

    expect(root.textContent).toContain('The text is empty.');
  });

  it('shows the busy label and ignores a second submit while adding', async () => {
    const { fixture, root, submitted } = await render();
    type(root, 'x');
    fixture.componentRef.setInput('submitting', true);
    await fixture.whenStable();

    submit(root);

    expect(root.textContent).toContain('Adding…');
    expect(submitted).not.toHaveBeenCalled();
  });

  it('empties the box when the clear signal changes', async () => {
    const { fixture, root } = await render();
    const box = type(root, 'x');
    await fixture.whenStable();

    fixture.componentRef.setInput('clearSignal', 1);
    await fixture.whenStable();

    expect(box.value).toBe('');
  });
});
