import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { FileDropZone } from './file-drop-zone';

describe('FileDropZone', () => {
  let fixture: ComponentFixture<FileDropZone>;
  let selected: File[][];

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function picker(): HTMLInputElement {
    return requireElement(root(), 'input[type="file"]', HTMLInputElement);
  }

  function zone(): HTMLElement {
    return requireElement(root(), '.zone', HTMLElement);
  }

  function dropEvent(type: string, files: File[]): Event {
    const event = new Event(type, { cancelable: true });
    Object.defineProperty(event, 'dataTransfer', { value: { files } });
    return event;
  }

  async function render(inputs: Record<string, unknown> = {}): Promise<void> {
    fixture = TestBed.createComponent(FileDropZone);
    fixture.componentRef.setInput('zoneId', 'upload');
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    selected = [];
    fixture.componentInstance.filesSelected.subscribe((files) => selected.push(files));
    await fixture.whenStable();
  }

  it('hides the native picker from keyboard and screen readers', async () => {
    await render({ accept: '.txt,.md' });

    expect(picker().tabIndex).toBe(-1);
    expect(picker().getAttribute('aria-hidden')).toBe('true');
    expect(picker().multiple).toBe(true);
    expect(picker().getAttribute('accept')).toBe('.txt,.md');
  });

  it('opens the picker from the Choose files button', async () => {
    await render();
    const open = vi.spyOn(picker(), 'click');

    requireElement(root(), 'button', HTMLButtonElement).click();

    expect(open).toHaveBeenCalledOnce();
  });

  it('shows the hint', async () => {
    await render({ hint: 'Accepted: .txt, .md.' });

    expect(root().querySelector('.hint')?.textContent).toBe('Accepted: .txt, .md.');
  });

  it('shows the drop text while a drag is over the zone', async () => {
    await render();

    zone().dispatchEvent(new Event('dragover', { cancelable: true }));
    await fixture.whenStable();

    expect(root().querySelector('.drag-text')?.textContent).toBe('Drop to upload');

    zone().dispatchEvent(new Event('dragleave'));
    await fixture.whenStable();

    expect(root().querySelector('.drag-text')?.textContent).toBe('Drag files here, or');
  });

  it('keeps the drag state when the pointer moves onto a child of the zone', async () => {
    await render();
    zone().dispatchEvent(new Event('dragover', { cancelable: true }));
    await fixture.whenStable();

    const child = requireElement(zone(), 'button', HTMLButtonElement);
    zone().dispatchEvent(new FocusEvent('dragleave', { relatedTarget: child }));
    await fixture.whenStable();

    expect(root().querySelector('.drag-text')?.textContent).toBe('Drop to upload');
  });

  it('emits the dropped files', async () => {
    await render();
    const file = new File(['text'], 'plan.md');

    zone().dispatchEvent(dropEvent('drop', [file]));

    expect(selected).toEqual([[file]]);
  });

  it('marks the button aria-disabled, not disabled, so it keeps focus', async () => {
    await render({ disabled: true });

    const button = requireElement(root(), 'button', HTMLButtonElement);

    expect(button.getAttribute('aria-disabled')).toBe('true');
    expect(button.disabled).toBe(false);
  });

  it('shows no spinner while disabled and does not open the picker', async () => {
    await render({ disabled: true });
    const open = vi.spyOn(picker(), 'click');
    const button = requireElement(root(), 'button', HTMLButtonElement);

    button.click();

    expect(button.querySelector('.spinner')).toBeNull();
    expect(open).not.toHaveBeenCalled();
  });

  it('ignores a drop while disabled', async () => {
    await render({ disabled: true });

    zone().dispatchEvent(dropEvent('drop', [new File(['text'], 'plan.md')]));

    expect(selected).toEqual([]);
  });

  it('describes the button by the messages and shows them in an alert list', async () => {
    await render({ messages: ['plan.md: Too large.'] });

    expect(root().querySelector('[role="alert"] li')?.textContent).toBe('plan.md: Too large.');
    expect(
      requireElement(root(), 'button', HTMLButtonElement).getAttribute('aria-describedby'),
    ).toBe('upload-messages');
  });

  it('describes the button by an outside hint and by the messages', async () => {
    await render({ describedBy: 'upload-hint', messages: ['plan.md: Too large.'] });

    expect(
      requireElement(root(), 'button', HTMLButtonElement).getAttribute('aria-describedby'),
    ).toBe('upload-hint upload-messages');
  });

  it('has no alert and no description while there are no messages', async () => {
    await render();

    expect(root().querySelector('[role="alert"]')).toBeNull();
    expect(
      requireElement(root(), 'button', HTMLButtonElement).getAttribute('aria-describedby'),
    ).toBeNull();
  });

  it('moves focus to the button when focus() is called', async () => {
    await render();

    fixture.componentInstance.focus();

    expect(document.activeElement).toBe(requireElement(root(), 'button', HTMLButtonElement));
  });
});
