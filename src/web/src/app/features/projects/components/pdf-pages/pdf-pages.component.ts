import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  ViewEncapsulation,
  afterNextRender,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { PdfEngine, type PdfDocument } from '../../data-access/pdf-engine';

/** Pages are drawn at most this many device pixels per CSS pixel; more only costs memory. */
const MAX_DENSITY = 2;
/** A page starts drawing this far before it scrolls into view. */
const RENDER_AHEAD_MARGIN = '300px 0px';
/** Space the page column leaves inside the scroll region, in CSS pixels. */
const REGION_PADDING_PX = 32;
const PAGE_ATTRIBUTE = 'data-page';

/** A page placeholder: its number and size in CSS pixels, which its own viewport corrects when drawn. */
interface PageBox {
  readonly number: number;
  readonly width: number;
  readonly height: number;
}

/**
 * The pages of a PDF in one scroll region. pdf.js opens the file (lazily, through `PdfEngine`);
 * a page is drawn only when it is about to scroll into view, so a long file stays light. Each
 * page is a canvas (hidden from assistive technology) with a selectable text layer over it. It
 * reports `loadFailed` when the file cannot be opened or a page cannot be drawn.
 *
 * Encapsulation is off because pdf.js creates the text layer's spans itself, so component-scoped
 * styles cannot reach them; every rule in the stylesheet starts with the `rm-pdf-pages` element.
 */
@Component({
  selector: 'rm-pdf-pages',
  templateUrl: './pdf-pages.component.html',
  styleUrl: './pdf-pages.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
})
export class PdfPagesComponent {
  readonly file = input.required<Blob>();
  readonly loadFailed = output();

  private readonly engine = inject(PdfEngine);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly region = viewChild.required<ElementRef<HTMLElement>>('region');

  protected readonly pages = signal<readonly PageBox[]>([]);
  protected readonly currentPage = signal(1);

  private pdf: PdfDocument | null = null;
  /** The width each page is fitted to, in CSS pixels; 0 when the region has no width yet. */
  private availableWidth = 0;
  /** Counts opens and releases; a file that finishes opening after either is destroyed at once. */
  private opens = 0;
  private readonly started = new Set<number>();
  private readonly visible = new Set<number>();
  private observers: IntersectionObserver[] = [];

  constructor() {
    effect(() => {
      const file = this.file();
      untracked(() => {
        void this.open(file);
      });
    });
    inject(DestroyRef).onDestroy(() => {
      this.release();
    });
  }

  private async open(file: Blob): Promise<void> {
    this.release();
    const attempt = this.opens;
    try {
      const pdf = await this.engine.open(await file.arrayBuffer());
      if (attempt !== this.opens) {
        await pdf.destroy();
        return;
      }
      this.pdf = pdf;
      await this.layOut(pdf);
      if (attempt !== this.opens) {
        return;
      }
      afterNextRender(
        () => {
          this.observePages();
        },
        { injector: this.injector },
      );
    } catch {
      if (attempt === this.opens) {
        this.loadFailed.emit();
      }
    }
  }

  /** Every page gets the first page's size until it is drawn, so the scroll bar is right at once. */
  private async layOut(pdf: PdfDocument): Promise<void> {
    const first = await pdf.page(1);
    this.availableWidth = this.region().nativeElement.clientWidth - REGION_PADDING_PX;
    const scale = this.scaleFor(first.sizeAt(1).width);
    const size = first.sizeAt(scale);
    this.pages.set(
      Array.from({ length: pdf.pageCount }, (_, index) => ({
        number: index + 1,
        width: size.width,
        height: size.height,
      })),
    );
  }

  private scaleFor(naturalWidth: number): number {
    return this.availableWidth > 0 ? this.availableWidth / naturalWidth : 1;
  }

  private observePages(): void {
    if (typeof IntersectionObserver === 'undefined') {
      return;
    }
    const region = this.region().nativeElement;
    const drawing = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            void this.draw(entry.target);
          }
        }
      },
      { root: region, rootMargin: RENDER_AHEAD_MARGIN },
    );
    const reading = new IntersectionObserver(
      (entries) => {
        this.updateCurrentPage(entries);
      },
      { root: region },
    );
    this.observers = [drawing, reading];
    for (const page of this.host.nativeElement.querySelectorAll('.page')) {
      drawing.observe(page);
      reading.observe(page);
    }
  }

  private updateCurrentPage(entries: readonly IntersectionObserverEntry[]): void {
    for (const entry of entries) {
      const number = pageNumberOf(entry.target);
      if (number !== null) {
        if (entry.isIntersecting) {
          this.visible.add(number);
        } else {
          this.visible.delete(number);
        }
      }
    }
    if (this.visible.size > 0) {
      this.currentPage.set(Math.min(...this.visible));
    }
  }

  private async draw(element: Element): Promise<void> {
    const number = pageNumberOf(element);
    const pdf = this.pdf;
    const canvas = element.querySelector('canvas');
    const text = element.querySelector<HTMLElement>('.text-layer');
    if (number === null || pdf === null || canvas === null || text === null) {
      return;
    }
    if (this.started.has(number)) {
      return;
    }
    this.started.add(number);
    try {
      const page = await pdf.page(number);
      const scale = this.scaleFor(page.sizeAt(1).width);
      const size = page.sizeAt(scale);
      this.pages.update((boxes) =>
        boxes.map((box) =>
          box.number === number ? { number, width: size.width, height: size.height } : box,
        ),
      );
      const density = Math.min(this.view?.devicePixelRatio ?? 1, MAX_DENSITY);
      await page.render(canvas, text, scale, density);
    } catch {
      this.loadFailed.emit();
    }
  }

  private release(): void {
    for (const observer of this.observers) {
      observer.disconnect();
    }
    this.observers = [];
    this.started.clear();
    this.visible.clear();
    this.opens += 1;
    this.pages.set([]);
    this.currentPage.set(1);
    const pdf = this.pdf;
    this.pdf = null;
    if (pdf !== null) {
      void pdf.destroy();
    }
  }
}

function pageNumberOf(element: Element): number | null {
  const value = Number(element.getAttribute(PAGE_ATTRIBUTE));
  return Number.isInteger(value) && value > 0 ? value : null;
}
