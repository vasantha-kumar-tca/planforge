import { Component, input } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { Icon } from '../icon/icon';
import { IconButton } from './icon-button';

@Component({
  imports: [IconButton, Icon],
  template: `
    <button rmIconButton type="button" [label]="label()">
      <rm-icon name="pencil" />
    </button>
  `,
})
class Host {
  readonly label = input('Edit Atlas');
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

  it('takes its accessible name from the required label', () => {
    expect(button.getAttribute('aria-label')).toBe('Edit Atlas');
  });

  it('follows a changed label', async () => {
    fixture.componentRef.setInput('label', 'Delete Atlas');
    await fixture.whenStable();

    expect(button.getAttribute('aria-label')).toBe('Delete Atlas');
  });

  it('shows no tooltip at rest', () => {
    expect(tooltip()).toBeNull();
  });

  it('shows the label as a tooltip on hover and hides it when the pointer leaves', async () => {
    button.dispatchEvent(new MouseEvent('mouseenter'));
    await fixture.whenStable();
    expect(tooltip()?.textContent).toBe('Edit Atlas');

    button.dispatchEvent(new MouseEvent('mouseleave'));
    await fixture.whenStable();
    expect(tooltip()).toBeNull();
  });

  it('shows the tooltip on keyboard focus and hides it on blur', async () => {
    button.dispatchEvent(new FocusEvent('focus'));
    await fixture.whenStable();
    expect(tooltip()?.textContent).toBe('Edit Atlas');

    button.dispatchEvent(new FocusEvent('blur'));
    await fixture.whenStable();
    expect(tooltip()).toBeNull();
  });

  it('hides the tooltip with Escape while the pointer is still over the button', async () => {
    button.dispatchEvent(new MouseEvent('mouseenter'));
    await fixture.whenStable();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    await fixture.whenStable();

    expect(tooltip()).toBeNull();
  });

  it('keeps the tooltip out of the accessibility tree', async () => {
    button.dispatchEvent(new FocusEvent('focus'));
    await fixture.whenStable();

    expect(tooltip()?.getAttribute('aria-hidden')).toBe('true');
  });
});
