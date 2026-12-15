import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type Mock } from 'vitest';
import { PDF_JS_LOADER, type PdfJsModule } from '../../data-access/pdf-engine';
import { PdfPagesComponent } from './pdf-pages.component';

interface Observed {
  readonly callback: IntersectionObserverCallback;
  readonly targets: Element[];
  disconnected: boolean;
}

class FakeIntersectionObserver {
  static readonly all: Observed[] = [];
  private readonly entry: Observed;

  constructor(callback: IntersectionObserverCallback) {
    this.entry = { callback, targets: [], disconnected: false };
    FakeIntersectionObserver.all.push(this.entry);
  }

  observe(target: Element): void {
    this.entry.targets.push(target);
  }

  disconnect(): void {
    this.entry.disconnected = true;
  }
}

interface Shown {
  readonly fixture: ComponentFixture<PdfPagesComponent>;
  readonly host: HTMLElement;
  readonly failed: Mock;
}

interface Fake {
  readonly module: PdfJsModule;
  readonly drawn: number[];
  readonly destroyed: { count: number };
}

interface PageSize {
  readonly width: number;
  readonly height: number;
}

const DEFAULT_SIZE: PageSize = { width: 100, height: 200 };

interface FakeOptions {
  readonly pages: number;
  readonly failOpen?: boolean;
  readonly failDraw?: boolean;
  /** Natural size per page (the last one repeats); every page is 100 x 200 by default. */
  readonly sizes?: readonly PageSize[];
  /** Opening the file waits for this promise. */
  readonly opening?: Promise<void>;
}

function fakeModule(options: FakeOptions): Fake {
  const drawn: number[] = [];
  const destroyed = { count: 0 };
  const sizes = options.sizes ?? [DEFAULT_SIZE];
  const sizeOf = (number: number): PageSize =>
    sizes[Math.min(number, sizes.length) - 1] ?? DEFAULT_SIZE;
  const module = {
    GlobalWorkerOptions: { workerSrc: '' },
    getDocument: () => ({
      promise:
        options.failOpen === true
          ? Promise.reject(new Error('Invalid PDF'))
          : (options.opening ?? Promise.resolve()).then(() => ({
              numPages: options.pages,
              getPage: (number: number) =>
                Promise.resolve({
                  getViewport: ({ scale }: { scale: number }) => ({
                    width: sizeOf(number).width * scale,
                    height: sizeOf(number).height * scale,
                  }),
                  render: () => {
                    drawn.push(number);
                    return {
                      promise:
                        options.failDraw === true
                          ? Promise.reject(new Error('x'))
                          : Promise.resolve(),
                    };
                  },
                  streamTextContent: () => new ReadableStream(),
                  cleanup: () => undefined,
                }),
            })),
      destroy: () => {
        destroyed.count += 1;
        return Promise.resolve();
      },
    }),
    TextLayer: class {
      render(): Promise<void> {
        return Promise.resolve();
      }
    },
  } as unknown as PdfJsModule;
  return { module, drawn, destroyed };
}

describe('PdfPagesComponent', () => {
  beforeEach(() => {
    FakeIntersectionObserver.all.length = 0;
    vi.stubGlobal('IntersectionObserver', FakeIntersectionObserver);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  async function show(fake: Fake): Promise<Shown> {
    TestBed.configureTestingModule({
      providers: [{ provide: PDF_JS_LOADER, useValue: () => Promise.resolve(fake.module) }],
    });
    const fixture = TestBed.createComponent(PdfPagesComponent);
    const failed = vi.fn();
    fixture.componentInstance.loadFailed.subscribe(failed);
    fixture.componentRef.setInput('file', new Blob(['%PDF']));
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(host.querySelectorAll('.page').length + failed.mock.calls.length).toBeGreaterThan(0);
    });
    return { fixture, host, failed };
  }

  function intersect(target: Element | undefined): void {
    const drawing = FakeIntersectionObserver.all.at(0);
    if (target === undefined || drawing === undefined) {
      throw new Error('No page is observed.');
    }
    drawing.callback(
      [{ target, isIntersecting: true } as IntersectionObserverEntry],
      drawing as unknown as IntersectionObserver,
    );
  }

  it('makes a placeholder for every page and shows the page count', async () => {
    const { host } = await show(fakeModule({ pages: 3 }));

    expect(host.querySelectorAll('.page')).toHaveLength(3);
    expect(host.querySelector('.indicator')?.textContent).toBe('Page 1 of 3');
    expect(host.querySelector('canvas')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('draws a page only when it comes into view, and only once', async () => {
    const fake = fakeModule({ pages: 3 });
    const { host } = await show(fake);
    expect(fake.drawn).toEqual([]);

    const second = host.querySelectorAll('.page')[1];
    intersect(second);
    intersect(second);

    await vi.waitFor(() => {
      expect(fake.drawn).toEqual([2]);
    });
  });

  it('shows no page indicator until the page count is known', async () => {
    const { host, failed } = await show(fakeModule({ pages: 1, failOpen: true }));

    expect(failed).toHaveBeenCalledOnce();
    expect(host.querySelector('.indicator')).toBeNull();
  });

  it('reports a file that cannot be opened', async () => {
    const { failed } = await show(fakeModule({ pages: 1, failOpen: true }));

    expect(failed).toHaveBeenCalledOnce();
  });

  it('sizes each page from its own viewport, so a landscape page is not stretched', async () => {
    const fake = fakeModule({
      pages: 2,
      sizes: [
        { width: 100, height: 200 },
        { width: 300, height: 100 },
      ],
    });
    const { fixture, host } = await show(fake);
    const pages = host.querySelectorAll<HTMLElement>('.page');
    const ratio = (page: HTMLElement | undefined): number =>
      page === undefined ? 0 : parseFloat(page.style.width) / parseFloat(page.style.height);
    expect(ratio(pages[1])).toBeCloseTo(0.5);

    intersect(pages[1]);
    await vi.waitFor(() => {
      expect(fake.drawn).toEqual([2]);
    });
    fixture.detectChanges();

    expect(ratio(pages[1])).toBeCloseTo(3);
    expect(ratio(pages[0])).toBeCloseTo(0.5);
  });

  it('destroys a file that finishes opening after the preview went away', async () => {
    let finishOpening: () => void = () => undefined;
    const opening = new Promise<void>((resolve) => {
      finishOpening = resolve;
    });
    const fake = fakeModule({ pages: 1, opening });
    TestBed.configureTestingModule({
      providers: [{ provide: PDF_JS_LOADER, useValue: () => Promise.resolve(fake.module) }],
    });
    const fixture = TestBed.createComponent(PdfPagesComponent);
    fixture.componentRef.setInput('file', new Blob(['%PDF']));
    await fixture.whenStable();
    fixture.destroy();

    finishOpening();

    await vi.waitFor(() => {
      expect(fake.destroyed.count).toBe(1);
    });
  });

  it('reports a page that cannot be drawn', async () => {
    const { host, failed } = await show(fakeModule({ pages: 1, failDraw: true }));

    intersect(host.querySelector('.page') ?? undefined);

    await vi.waitFor(() => {
      expect(failed).toHaveBeenCalledOnce();
    });
  });

  it('frees the document and the observers when it goes away', async () => {
    const fake = fakeModule({ pages: 2 });
    const { fixture } = await show(fake);

    fixture.destroy();

    expect(fake.destroyed.count).toBe(1);
    expect(FakeIntersectionObserver.all.every((entry) => entry.disconnected)).toBe(true);
  });
});
