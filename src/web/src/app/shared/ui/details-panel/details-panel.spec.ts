import { Component, input, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { setViewport } from '../testing/viewport.testing';
import { DetailsPanel } from './details-panel';

@Component({
  imports: [DetailsPanel],
  template: `
    <button type="button" class="opener">Open</button>
    <rm-details-panel
      heading="Angular"
      panelId="details-panel"
      [open]="open()"
      (closed)="closeCount.update((n) => n + 1)"
    >
      <p class="detail">Why this technology.</p>
      <button rmPanelFooter type="button" class="footer-action">Swap technology</button>
    </rm-details-panel>
  `,
})
class Host {
  readonly open = input(true);
  readonly closeCount = signal(0);
}

describe('DetailsPanel', () => {
  let fixture: ComponentFixture<Host>;
  let element: HTMLElement;

  async function render(open = true): Promise<void> {
    fixture = TestBed.createComponent(Host);
    fixture.componentRef.setInput('open', open);
    element = fixture.nativeElement as HTMLElement;
    document.body.append(element);
    await fixture.whenStable();
  }

  afterEach(() => {
    element.remove();
    setViewport('narrow');
  });

  function dialog(): HTMLDialogElement {
    return requireElement(element, 'dialog', HTMLDialogElement);
  }

  describe('from 1200px', () => {
    beforeEach(() => {
      setViewport('column');
    });

    it('is a non-modal column labelled by its heading, with no dialog', async () => {
      await render();

      const panel = requireElement(element, 'aside', HTMLElement);
      expect(element.querySelector('dialog')).toBeNull();
      expect(panel.getAttribute('aria-labelledby')).toBe(element.querySelector('h2')?.id);
      expect(element.querySelector('h2')?.textContent).toBe('Angular');
    });

    it('projects the body and the footer, with a fixed head, a scrolling body and a footer', async () => {
      await render();

      expect(element.querySelector('.body .detail')?.textContent).toBe('Why this technology.');
      expect(element.querySelector('.footer .footer-action')).not.toBeNull();
      expect(element.querySelector('.head')).not.toBeNull();
    });

    it('renders nothing while closed', async () => {
      await render(false);

      expect(element.querySelector('aside')).toBeNull();
    });

    it('emits closed on Escape from inside the panel', async () => {
      await render();

      requireElement(element, '.detail', HTMLElement).dispatchEvent(
        new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }),
      );

      expect(fixture.componentInstance.closeCount()).toBe(1);
    });

    it('marks the Escape it used as handled, so the toast host does not close a toast with it', async () => {
      await render();
      const escape = new KeyboardEvent('keydown', {
        key: 'Escape',
        bubbles: true,
        cancelable: true,
      });

      requireElement(element, '.detail', HTMLElement).dispatchEvent(escape);

      expect(escape.defaultPrevented).toBe(true);
    });

    it('ignores Escape while closed', async () => {
      await render(false);

      requireElement(element, 'rm-details-panel', HTMLElement).dispatchEvent(
        new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }),
      );

      expect(fixture.componentInstance.closeCount()).toBe(0);
    });

    it('puts the id it was given on the panel', async () => {
      await render();

      expect(requireElement(element, 'aside', HTMLElement).id).toBe('details-panel');
    });

    it('emits closed from the Close button', async () => {
      await render();

      requireElement(element, 'button[aria-label="Close details"]', HTMLButtonElement).click();

      expect(fixture.componentInstance.closeCount()).toBe(1);
    });
  });

  describe('from 600px to 1199px', () => {
    beforeEach(() => {
      setViewport('wide');
    });

    it('is a modal sheet from the right edge', async () => {
      await render();

      expect(dialog().open).toBe(true);
      expect(dialog().classList.contains('right')).toBe(true);
      expect(dialog().classList.contains('bottom')).toBe(false);
      expect(dialog().getAttribute('aria-labelledby')).toBe(element.querySelector('h2')?.id);
      expect(element.querySelector('aside')).toBeNull();
    });

    it('stays closed until opened, then opens', async () => {
      await render(false);
      expect(dialog().open).toBe(false);

      fixture.componentRef.setInput('open', true);
      await fixture.whenStable();

      expect(dialog().open).toBe(true);
    });

    it('asks the owner to close on Escape instead of closing itself', async () => {
      await render();

      const cancel = new Event('cancel', { cancelable: true });
      dialog().dispatchEvent(cancel);

      expect(cancel.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.closeCount()).toBe(1);
      expect(dialog().open).toBe(true);
    });

    it('asks the owner to close on a click on the scrim, not on the content', async () => {
      await render();

      requireElement(element, '.body', HTMLElement).click();
      expect(fixture.componentInstance.closeCount()).toBe(0);

      dialog().click();
      expect(fixture.componentInstance.closeCount()).toBe(1);
    });

    it('returns focus to the element that opened it when it closes', async () => {
      await render(false);
      const opener = requireElement(element, '.opener', HTMLButtonElement);
      opener.focus();

      fixture.componentRef.setInput('open', true);
      await fixture.whenStable();
      requireElement(element, '.footer-action', HTMLButtonElement).focus();

      fixture.componentRef.setInput('open', false);
      await fixture.whenStable();

      expect(dialog().open).toBe(false);
      expect(document.activeElement).toBe(opener);
    });
  });

  describe('below 600px', () => {
    it('is a modal sheet from the bottom edge', async () => {
      setViewport('narrow');
      await render();

      expect(dialog().open).toBe(true);
      expect(dialog().classList.contains('bottom')).toBe(true);
      expect(dialog().classList.contains('right')).toBe(false);
    });

    it('changes mode when the window is resized', async () => {
      setViewport('narrow');
      await render();

      setViewport('column');
      await fixture.whenStable();

      expect(element.querySelector('dialog')).toBeNull();
      expect(element.querySelector('aside')).not.toBeNull();
    });
  });
});
