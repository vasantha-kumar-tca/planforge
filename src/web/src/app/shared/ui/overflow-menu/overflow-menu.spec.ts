import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { OverflowMenu, type OverflowMenuItem } from './overflow-menu';

const ITEMS: readonly OverflowMenuItem[] = [
  { id: 'edit', label: 'Edit' },
  { id: 'reject', label: 'Reject' },
  { id: 'delete', label: 'Delete' },
];

@Component({
  imports: [OverflowMenu],
  template: `
    <rm-overflow-menu
      label="More actions for Atlas"
      [items]="items"
      [disabled]="disabled()"
      [tabbable]="tabbable()"
      (selected)="picked.set($event)"
    />
    <button type="button" class="outside">Outside</button>
  `,
})
class Host {
  readonly items = ITEMS;
  readonly picked = signal('');
  readonly disabled = signal(false);
  readonly tabbable = signal(true);
}

function press(target: Element, key: string): void {
  target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
}

describe('OverflowMenu', () => {
  let fixture: ComponentFixture<Host>;
  let element: HTMLElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    element = fixture.nativeElement as HTMLElement;
    document.body.append(element);
    await fixture.whenStable();
  });

  afterEach(() => {
    element.remove();
  });

  function trigger(): HTMLButtonElement {
    return requireElement(element, 'button[aria-haspopup]', HTMLButtonElement);
  }

  function menu(): Element | null {
    return element.querySelector('[role="menu"]');
  }

  function menuItems(): HTMLButtonElement[] {
    return Array.from(element.querySelectorAll<HTMLButtonElement>('[role="menuitem"]'));
  }

  async function openFromKeyboard(key = 'ArrowDown'): Promise<void> {
    trigger().focus();
    press(trigger(), key);
    await fixture.whenStable();
  }

  it('opens the trigger tooltip leftwards because the menu sits at the right edge of a row', () => {
    expect(trigger().querySelector('.tooltip')?.classList.contains('align-end')).toBe(true);
  });

  it('leaves the trigger out of the Tab order when it is not tabbable', async () => {
    expect(trigger().hasAttribute('tabindex')).toBe(false);

    fixture.componentInstance.tabbable.set(false);
    await fixture.whenStable();

    expect(trigger().getAttribute('tabindex')).toBe('-1');
  });

  it('is closed at first, and the trigger announces a menu', () => {
    expect(menu()).toBeNull();
    expect(trigger().getAttribute('aria-label')).toBe('More actions for Atlas');
    expect(trigger().getAttribute('aria-haspopup')).toBe('menu');
    expect(trigger().getAttribute('aria-expanded')).toBe('false');
  });

  it('disables the trigger while it is disabled', async () => {
    fixture.componentInstance.disabled.set(true);
    await fixture.whenStable();

    expect(trigger().disabled).toBe(true);
  });

  it('opens on click with role menu and focus on the first item', async () => {
    trigger().click();
    await fixture.whenStable();

    expect(menu()).not.toBeNull();
    expect(trigger().getAttribute('aria-expanded')).toBe('true');
    expect(menuItems().map((item) => item.textContent.trim())).toEqual([
      'Edit',
      'Reject',
      'Delete',
    ]);
    expect(document.activeElement).toBe(menuItems()[0]);
  });

  it('opens on the last item with ArrowUp from the trigger', async () => {
    await openFromKeyboard('ArrowUp');

    expect(document.activeElement).toBe(menuItems()[2]);
  });

  it('moves with the arrow keys, wraps, and jumps with Home and End', async () => {
    await openFromKeyboard();

    press(menuItems()[0], 'ArrowDown');
    expect(document.activeElement).toBe(menuItems()[1]);

    press(menuItems()[1], 'ArrowUp');
    press(menuItems()[0], 'ArrowUp');
    expect(document.activeElement).toBe(menuItems()[2]);

    press(menuItems()[2], 'ArrowDown');
    expect(document.activeElement).toBe(menuItems()[0]);

    press(menuItems()[0], 'End');
    expect(document.activeElement).toBe(menuItems()[2]);

    press(menuItems()[2], 'Home');
    expect(document.activeElement).toBe(menuItems()[0]);
  });

  it('closes on Escape and returns focus to the trigger', async () => {
    await openFromKeyboard();

    press(menuItems()[1], 'Escape');
    await fixture.whenStable();

    expect(menu()).toBeNull();
    expect(document.activeElement).toBe(trigger());
  });

  it('closes on Tab and returns focus to the trigger', async () => {
    await openFromKeyboard();

    press(menuItems()[0], 'Tab');
    await fixture.whenStable();

    expect(menu()).toBeNull();
    expect(document.activeElement).toBe(trigger());
  });

  it('emits the picked id, closes and returns focus to the trigger', async () => {
    await openFromKeyboard();

    menuItems()[1].click();
    await fixture.whenStable();

    expect(fixture.componentInstance.picked()).toBe('reject');
    expect(menu()).toBeNull();
    expect(document.activeElement).toBe(trigger());
  });

  it('closes on a click outside the menu', async () => {
    trigger().click();
    await fixture.whenStable();

    requireElement(element, '.outside', HTMLButtonElement).click();
    await fixture.whenStable();

    expect(menu()).toBeNull();
  });

  it('toggles closed when the trigger is clicked again', async () => {
    trigger().click();
    await fixture.whenStable();
    trigger().click();
    await fixture.whenStable();

    expect(menu()).toBeNull();
  });
});
