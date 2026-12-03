import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { Toast } from './toast';

describe('Toast', () => {
  let fixture: ComponentFixture<Toast>;
  let root: HTMLElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(Toast);
    root = fixture.nativeElement as HTMLElement;
    fixture.componentRef.setInput('message', 'Added Rahul Mehta to the resource pool.');
    await fixture.whenStable();
  });

  it('shows the message and is not a live region', () => {
    expect(root.textContent).toContain('Added Rahul Mehta to the resource pool.');
    expect(root.querySelector('[role], [aria-live]')).toBeNull();
  });

  it('marks its check icon as decorative', () => {
    expect(root.querySelector('rm-icon svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('closes from the Close message button', () => {
    const closed = vi.fn();
    fixture.componentInstance.closed.subscribe(closed);

    requireElement(root, 'button[aria-label="Close message"]', HTMLButtonElement).click();

    expect(closed).toHaveBeenCalledOnce();
  });

  it('has no action button unless one is named', () => {
    expect(root.querySelectorAll('button')).toHaveLength(1);
  });

  it('shows the action before Close and emits when it is pressed', async () => {
    const actionClicked = vi.fn();
    fixture.componentInstance.actionClicked.subscribe(actionClicked);
    fixture.componentRef.setInput('actionLabel', 'Undo');
    await fixture.whenStable();

    const buttons = root.querySelectorAll('button');
    buttons[0].click();

    expect(buttons[0].textContent.trim()).toBe('Undo');
    expect(buttons[1].getAttribute('aria-label')).toBe('Close message');
    expect(actionClicked).toHaveBeenCalledOnce();
  });
});
