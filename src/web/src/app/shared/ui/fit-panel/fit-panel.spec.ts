import { Component } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { FitPanel } from './fit-panel';

@Component({
  imports: [FitPanel],
  template: `
    <rm-fit-panel>
      <h2 fitPanelHeader id="items-heading">Items</h2>
      <p class="first">First</p>
      <p class="last">Last</p>
    </rm-fit-panel>
  `,
})
class Host {}

describe('FitPanel', () => {
  let fixture: ComponentFixture<Host>;
  let element: HTMLElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    element = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  it('keeps the header outside the body and projects the rest into the body', () => {
    const body = requireElement(element, '.body', HTMLElement);

    expect(element.querySelector('.header h2')?.textContent).toBe('Items');
    expect(body.querySelector('h2')).toBeNull();
    expect(body.querySelectorAll('p')).toHaveLength(2);
  });

  it('is never a tab stop, a region or a scroll root: the view owns the scrolling', () => {
    const body = requireElement(element, '.body', HTMLElement);

    expect(body.hasAttribute('tabindex')).toBe(false);
    expect(body.hasAttribute('role')).toBe(false);
    expect(element.querySelector('[data-scroll-root]')).toBeNull();
  });
});
