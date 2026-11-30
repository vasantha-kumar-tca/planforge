import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  type ElementRef,
  afterNextRender,
  booleanAttribute,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';

const OVERFLOW_TOLERANCE_PX = 1;

/**
 * A panel for a list that may be longer than the screen (docs/ux/design-system.md, "Fit-to-screen
 * panel"). Project the heading, count and actions into the `[fitPanelHeader]` slot; everything
 * else is the body. In fit-to-screen mode the stylesheet caps the panel at the height its page
 * gives it and the body scrolls; elsewhere the panel is as tall as its content.
 *
 * The body is a scroll region only while it really overflows: it is then focusable and named by
 * the heading, so a keyboard user can scroll it. A body that does not overflow has no tab stop.
 * Overflow is measured, not guessed from an item count.
 */
@Component({
  selector: 'rm-fit-panel',
  templateUrl: './fit-panel.html',
  styleUrl: './fit-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.has-sticky-head]': 'stickyHead()' },
})
export class FitPanel {
  /** The id of the heading projected into the header; it names the scroll region. */
  readonly labelledBy = input.required<string>();

  /**
   * Set when the body holds a table whose header row is sticky: revealed and focused rows are then
   * scrolled clear of that header (WCAG 2.4.11).
   */
  readonly stickyHead = input(false, { transform: booleanAttribute });

  protected readonly isOverflowing = signal(false);

  private readonly body = viewChild.required<ElementRef<HTMLElement>>('body');
  private readonly content = viewChild.required<ElementRef<HTMLElement>>('content');

  constructor() {
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      const observer = new ResizeObserver(() => {
        this.measure();
      });
      // The body changes size when the panel is capped or released; the content, when the list
      // grows or shrinks while the panel stays at its cap.
      observer.observe(this.body().nativeElement);
      observer.observe(this.content().nativeElement);
      destroyRef.onDestroy(() => {
        observer.disconnect();
      });
      this.measure();
    });
  }

  /**
   * Scrolls an element of the body into view without moving focus and without animation. Does
   * nothing while the body does not overflow: `scrollIntoView` would scroll every ancestor, so the
   * page itself would move and focus could end up off-screen.
   */
  reveal(element: HTMLElement): void {
    if (this.overflows()) {
      element.scrollIntoView({ block: 'nearest' });
    }
  }

  private measure(): void {
    this.isOverflowing.set(this.overflows());
  }

  /** Sub-pixel layouts report a content height a fraction above the box; that is not overflow. */
  private overflows(): boolean {
    const { scrollHeight, clientHeight } = this.body().nativeElement;
    return scrollHeight - clientHeight > OVERFLOW_TOLERANCE_PX;
  }
}
