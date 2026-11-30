import { Component, input, viewChild } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { notifyResize, setScrollSize } from '../testing/resize-observer.testing';
import { FitPanel } from './fit-panel';

@Component({
  imports: [FitPanel],
  template: `
    <rm-fit-panel labelledBy="items-heading" [stickyHead]="stickyHead()">
      <h2 fitPanelHeader id="items-heading">Items</h2>
      <p class="first">First</p>
      <p class="last">Last</p>
    </rm-fit-panel>
  `,
})
class Host {
  readonly stickyHead = input(false);
  readonly panel = viewChild.required(FitPanel);
}

describe('FitPanel', () => {
  let fixture: ComponentFixture<Host>;
  let element: HTMLElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    element = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  function body(): HTMLElement {
    return requireElement(element, '.body', HTMLElement);
  }

  async function resize(scrollHeight: number, clientHeight: number): Promise<void> {
    setScrollSize(body(), scrollHeight, clientHeight);
    notifyResize();
    await fixture.whenStable();
  }

  it('keeps the header outside the body and projects the rest into the body', () => {
    expect(element.querySelector('.header h2')?.textContent).toBe('Items');
    expect(body().querySelector('h2')).toBeNull();
    expect(body().querySelectorAll('p')).toHaveLength(2);
  });

  it('is not a tab stop or a region while its content fits', () => {
    expect(body().hasAttribute('tabindex')).toBe(false);
    expect(body().hasAttribute('role')).toBe(false);
    expect(body().hasAttribute('aria-labelledby')).toBe(false);
  });

  it('becomes a focusable region named by the heading while its content overflows', async () => {
    await resize(600, 200);

    expect(body().getAttribute('tabindex')).toBe('0');
    expect(body().getAttribute('role')).toBe('region');
    expect(body().getAttribute('aria-labelledby')).toBe('items-heading');
  });

  it('stops being a tab stop when the content shrinks to fit again', async () => {
    await resize(600, 200);
    await resize(200, 200);

    expect(body().hasAttribute('tabindex')).toBe(false);
    expect(body().hasAttribute('role')).toBe(false);
  });

  it('does not count a sub-pixel difference between content and box as overflow', async () => {
    await resize(200.6, 200);

    expect(body().hasAttribute('tabindex')).toBe(false);
  });

  describe('reveal', () => {
    function spyOnScroll(): ReturnType<typeof vi.fn> {
      const last = requireElement(element, '.last', HTMLElement);
      const scrollIntoView = vi.fn();
      last.scrollIntoView = scrollIntoView;
      return scrollIntoView;
    }

    function reveal(): void {
      fixture.componentInstance.panel().reveal(requireElement(element, '.last', HTMLElement));
    }

    it('scrolls an element of an overflowing body into view without smooth scrolling', () => {
      const scrollIntoView = spyOnScroll();
      setScrollSize(body(), 600, 200);

      reveal();

      expect(scrollIntoView).toHaveBeenCalledWith({ block: 'nearest' });
    });

    it('does nothing when the body does not overflow, so the page itself never scrolls', () => {
      const scrollIntoView = spyOnScroll();
      setScrollSize(body(), 200, 200);

      reveal();

      expect(scrollIntoView).not.toHaveBeenCalled();
    });

    it('does nothing for a sub-pixel difference between content and box', () => {
      const scrollIntoView = spyOnScroll();
      setScrollSize(body(), 200.6, 200);

      reveal();

      expect(scrollIntoView).not.toHaveBeenCalled();
    });
  });

  it('marks the panel when its body holds a sticky-header table', async () => {
    const panel = requireElement(element, 'rm-fit-panel', HTMLElement);
    expect(panel.classList.contains('has-sticky-head')).toBe(false);

    fixture.componentRef.setInput('stickyHead', true);
    await fixture.whenStable();

    expect(panel.classList.contains('has-sticky-head')).toBe(true);
  });
});
