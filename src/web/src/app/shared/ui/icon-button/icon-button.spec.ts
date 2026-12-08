import { Component, input } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { Icon } from '../icon/icon';
import { IconButton } from './icon-button';

@Component({
  imports: [IconButton, Icon],
  template: `
    <button
      rmIconButton
      type="button"
      [label]="label()"
      [shortcut]="shortcut()"
      [tooltipAlign]="tooltipAlign()"
    >
      <rm-icon name="pencil" />
    </button>
  `,
})
class Host {
  readonly label = input('Edit Atlas');
  readonly shortcut = input<string | null>(null);
  readonly tooltipAlign = input<'center' | 'end'>('center');
}

describe('IconButton', () => {
  let fixture: ComponentFixture<Host>;
  let button: HTMLButtonElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    button = requireElement(fixture.nativeElement as HTMLElement, 'button', HTMLButtonElement);
  });

  function tooltip(): Element | null {
    return button.querySelector('.tooltip');
  }

  function isShown(): boolean {
    return tooltip()?.classList.contains('visually-hidden') === false;
  }

  it('takes its accessible name from the required label', () => {
    expect(button.getAttribute('aria-label')).toBe('Edit Atlas');
  });

  it('follows a changed label', async () => {
    fixture.componentRef.setInput('label', 'Delete Atlas');
    await fixture.whenStable();

    expect(button.getAttribute('aria-label')).toBe('Delete Atlas');
  });

  it('attaches the tooltip text at rest through aria-describedby, visually hidden', () => {
    const id = button.getAttribute('aria-describedby') ?? '';

    expect(id).not.toBe('');
    expect(button.querySelector('#' + id)).toBe(tooltip());
    expect(tooltip()?.textContent).toBe('Edit Atlas');
    expect(isShown()).toBe(false);
  });

  it('keeps the described text in step with a changed label', async () => {
    fixture.componentRef.setInput('label', 'Delete Atlas');
    await fixture.whenStable();

    expect(tooltip()?.textContent).toBe('Delete Atlas');
  });

  it('shows the label as a tooltip on hover and hides it when the pointer leaves', async () => {
    button.dispatchEvent(new MouseEvent('mouseenter'));
    await fixture.whenStable();
    expect(isShown()).toBe(true);

    button.dispatchEvent(new MouseEvent('mouseleave'));
    await fixture.whenStable();
    expect(isShown()).toBe(false);
  });

  it('shows the tooltip on keyboard focus and hides it on blur', async () => {
    button.dispatchEvent(new FocusEvent('focus'));
    await fixture.whenStable();
    expect(isShown()).toBe(true);

    button.dispatchEvent(new FocusEvent('blur'));
    await fixture.whenStable();
    expect(isShown()).toBe(false);
  });

  it('hides the tooltip with Escape while the pointer is still over the button', async () => {
    button.dispatchEvent(new MouseEvent('mouseenter'));
    await fixture.whenStable();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    await fixture.whenStable();

    expect(isShown()).toBe(false);
  });

  it('keeps the tooltip out of the accessibility tree', async () => {
    button.dispatchEvent(new FocusEvent('focus'));
    await fixture.whenStable();

    expect(tooltip()?.getAttribute('aria-hidden')).toBe('true');
  });

  it('centres the tooltip by default', () => {
    expect(tooltip()?.classList.contains('align-end')).toBe(false);
  });

  it('lines the tooltip up with the right edge when tooltipAlign is end', async () => {
    fixture.componentRef.setInput('tooltipAlign', 'end');
    await fixture.whenStable();

    expect(tooltip()?.classList.contains('align-end')).toBe(true);
  });

  it('adds its keyboard shortcut to the tooltip but not to the accessible name', async () => {
    fixture.componentRef.setInput('shortcut', 'F2');
    await fixture.whenStable();

    expect(tooltip()?.textContent).toBe('Edit Atlas (F2)');
    expect(button.getAttribute('aria-label')).toBe('Edit Atlas');
  });
});
