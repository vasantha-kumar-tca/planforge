import { setViewport } from './app/shared/ui/testing/viewport.testing';

// jsdom does not implement the modal methods of <dialog>. This minimal stand-in reflects the
// `open` attribute and fires `close`, which is all the dialog component's specs rely on.
// Real browsers use their own implementation (focus trap, inert page, backdrop).
const dialogPrototype = HTMLDialogElement.prototype;

if (typeof dialogPrototype.showModal !== 'function') {
  dialogPrototype.showModal = function showModal(this: HTMLDialogElement): void {
    this.setAttribute('open', '');
  };
  dialogPrototype.close = function close(this: HTMLDialogElement): void {
    this.removeAttribute('open');
    this.dispatchEvent(new Event('close'));
  };
}

// jsdom does not implement `matchMedia` either. Specs start on a narrow screen; a spec that needs
// the table layout calls `setViewport('wide')` first.
setViewport('narrow');

// jsdom does not implement `scrollIntoView` (it does no layout). Specs that check a reveal spy on it.
if (typeof Element.prototype.scrollIntoView !== 'function') {
  Element.prototype.scrollIntoView = function scrollIntoView(): void {
    // No layout, nothing to scroll.
  };
}

// jsdom does not implement `ResizeObserver` (it does no layout). This stand-in never reports a size;
// a spec that checks fit-to-width stubs its own.
if (typeof globalThis.ResizeObserver !== 'function') {
  globalThis.ResizeObserver = class ResizeObserver {
    observe(): void {
      // No layout, nothing to measure.
    }
    unobserve(): void {
      // No layout, nothing to measure.
    }
    disconnect(): void {
      // Nothing was observed.
    }
  };
}

// jsdom does not implement `checkVisibility` (it does no layout). This stand-in treats an element
// as hidden when it or an ancestor has `display: none`, which is what the specs hide with.
if (typeof Element.prototype.checkVisibility !== 'function') {
  Element.prototype.checkVisibility = function checkVisibility(this: Element): boolean {
    return (
      getComputedStyle(this).display !== 'none' && (this.parentElement?.checkVisibility() ?? true)
    );
  };
}

// jsdom does not implement the Popover API. The CDK overlay opens a themed option list with
// `showPopover()` (top layer in real browsers); this stand-in only tracks the open state.
if (typeof HTMLElement.prototype.showPopover !== 'function') {
  HTMLElement.prototype.showPopover = function showPopover(this: HTMLElement): void {
    this.setAttribute('data-popover-open', '');
  };
  HTMLElement.prototype.hidePopover = function hidePopover(this: HTMLElement): void {
    this.removeAttribute('data-popover-open');
  };
}
