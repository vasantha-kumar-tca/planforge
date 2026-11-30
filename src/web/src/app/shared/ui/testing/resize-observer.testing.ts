type Callback = ResizeObserverCallback;

const observers = new Set<FakeResizeObserver>();

class FakeResizeObserver implements ResizeObserver {
  private readonly callback: Callback;

  constructor(callback: Callback) {
    this.callback = callback;
    observers.add(this);
  }

  observe(): void {
    // Specs fire the callbacks themselves with `notifyResize`.
  }

  unobserve(): void {
    // Nothing is tracked per element.
  }

  disconnect(): void {
    observers.delete(this);
  }

  fire(): void {
    this.callback([], this);
  }
}

/**
 * Spec helper (excluded from the application build). jsdom has no `ResizeObserver` and does no
 * layout, so this installs a stand-in that never fires on its own. `src/test-setup.ts` installs it.
 */
export function installResizeObserver(): void {
  window.ResizeObserver = FakeResizeObserver;
}

/** Tells every live observer that something was resized, as a browser does after layout. */
export function notifyResize(): void {
  for (const observer of [...observers]) {
    observer.fire();
  }
}

/**
 * Gives an element the scroll and client heights a browser would report. jsdom reports 0 for
 * both, which means "does not overflow"; a spec that wants an overflowing panel calls this and
 * then `notifyResize()`.
 */
export function setScrollSize(
  element: HTMLElement,
  scrollHeight: number,
  clientHeight: number,
): void {
  Object.defineProperty(element, 'scrollHeight', { configurable: true, value: scrollHeight });
  Object.defineProperty(element, 'clientHeight', { configurable: true, value: clientHeight });
}
