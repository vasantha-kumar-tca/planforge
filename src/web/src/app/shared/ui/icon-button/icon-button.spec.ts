import { Component, input } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { Icon } from '../icon/icon';
import { IconButton } from './icon-button';

@Component({
  imports: [IconButton, Icon],
  template: `
    <button rmIconButton type="button" [label]="label()" [shortcut]="shortcut()">
      <rm-icon name="pencil" />
    </button>
  `,
})
class Host {
  readonly label = input('Edit Atlas');
  readonly shortcut = input<string | null>(null);
}

describe('IconButton', () => {
  let fixture: ComponentFixture<Host>;
  let button: HTMLButtonElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    button = requireElement(fixture.nativeElement as HTMLElement, 'button', HTMLButtonElement);
  });

  afterEach(() => {
    fixture.destroy();
  });

  function description(): HTMLElement {
    return requireElement(button, '.visually-hidden', HTMLElement);
  }

  /** The visible tooltip: it lives in the top layer, outside the button. */
  function tooltip(): HTMLElement | null {
    return document.querySelector<HTMLElement>('.tooltip');
  }

  function tooltipHitArea(): HTMLElement {
    return requireElement(document.body, '.tooltip-hit-area', HTMLElement);
  }

  async function settle(): Promise<void> {
    await fixture.whenStable();
  }

  async function open(): Promise<void> {
    button.dispatchEvent(new MouseEvent('mouseenter'));
    await settle();
  }

  it('takes its accessible name from the required label', () => {
    expect(button.getAttribute('aria-label')).toBe('Edit Atlas');
  });

  it('follows a changed label', async () => {
    fixture.componentRef.setInput('label', 'Delete Atlas');
    await settle();

    expect(button.getAttribute('aria-label')).toBe('Delete Atlas');
  });

  it('attaches the tooltip text at rest through aria-describedby, with nothing shown', () => {
    expect(button.getAttribute('aria-describedby')).toBe(description().id);
    expect(description().textContent).toBe('Edit Atlas');
    expect(tooltip()).toBeNull();
  });

  it('keeps the described text in step with a changed label', async () => {
    fixture.componentRef.setInput('label', 'Delete Atlas');
    await settle();

    expect(description().textContent).toBe('Delete Atlas');
  });

  it('shows the label in a popover outside the button on hover', async () => {
    await open();

    expect(tooltip()?.textContent.trim()).toBe('Edit Atlas');
    expect(button.contains(tooltip())).toBe(false);
    expect(tooltipHitArea().closest('[data-popover-open]')).not.toBeNull();
  });

  it('shows the tooltip on keyboard focus and hides it on blur', async () => {
    button.dispatchEvent(new FocusEvent('focus'));
    await settle();
    expect(tooltip()).not.toBeNull();

    button.dispatchEvent(new FocusEvent('blur'));
    await settle();
    expect(tooltip()).toBeNull();
  });

  it('hides the tooltip when the pointer leaves for somewhere else', async () => {
    await open();

    button.dispatchEvent(new MouseEvent('mouseleave'));
    await settle();

    expect(tooltip()).toBeNull();
  });

  it('keeps the tooltip open while the pointer moves from the button onto it', async () => {
    await open();

    button.dispatchEvent(new MouseEvent('mouseleave', { relatedTarget: tooltip() }));
    await settle();

    expect(tooltip()).not.toBeNull();
  });

  it('keeps the tooltip open while the pointer moves from it back to the button', async () => {
    await open();

    tooltipHitArea().dispatchEvent(new MouseEvent('mouseleave', { relatedTarget: button }));
    await settle();

    expect(tooltip()).not.toBeNull();
  });

  it('hides the tooltip when the pointer leaves it for somewhere else', async () => {
    await open();

    tooltipHitArea().dispatchEvent(new MouseEvent('mouseleave'));
    await settle();

    expect(tooltip()).toBeNull();
  });

  it('hides the tooltip with Escape while the pointer is still over the button', async () => {
    await open();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    await settle();

    expect(tooltip()).toBeNull();
  });

  it('hides the tooltip with Escape pressed on the focused button, and lets the key through', async () => {
    button.dispatchEvent(new FocusEvent('focus'));
    await settle();
    const escape = new KeyboardEvent('keydown', {
      key: 'Escape',
      keyCode: 27,
      bubbles: true,
      cancelable: true,
    });

    button.dispatchEvent(escape);
    await settle();

    expect(tooltip()).toBeNull();
    expect(escape.defaultPrevented).toBe(false);
  });

  it('keeps the tooltip open when the pointer moves from it back onto the icon inside the button', async () => {
    await open();
    const icon = requireElement(button, 'rm-icon', HTMLElement);

    tooltipHitArea().dispatchEvent(new MouseEvent('mouseleave', { relatedTarget: icon }));
    await settle();

    expect(tooltip()).not.toBeNull();
  });

  it('hides the tooltip once the button is clicked', async () => {
    await open();

    button.click();
    await settle();

    expect(tooltip()).toBeNull();
  });

  it('keeps the visible tooltip out of the accessibility tree', async () => {
    await open();

    expect(tooltipHitArea().getAttribute('aria-hidden')).toBe('true');
  });

  it('adds its keyboard shortcut to the tooltip but not to the accessible name', async () => {
    fixture.componentRef.setInput('shortcut', 'F2');
    await open();

    expect(tooltip()?.textContent.trim()).toBe('Edit Atlas (F2)');
    expect(description().textContent).toBe('Edit Atlas (F2)');
    expect(button.getAttribute('aria-label')).toBe('Edit Atlas');
  });
});
