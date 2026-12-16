import { DOCUMENT } from '@angular/common';
import { Injectable, InjectionToken, inject } from '@angular/core';
import type { PageViewport } from 'pdfjs-dist';

/** The viewport pdf.js hands out for a page at one scale. */
export type PdfViewport = PageViewport;

interface PdfJsPage {
  getViewport(options: { scale: number }): PdfViewport;
  render(options: { canvas: HTMLCanvasElement; viewport: PdfViewport }): { promise: Promise<void> };
  streamTextContent(): ReadableStream;
  cleanup(): void;
}

interface PdfJsDocument {
  readonly numPages: number;
  getPage(pageNumber: number): Promise<PdfJsPage>;
}

interface PdfJsLoadingTask {
  readonly promise: Promise<PdfJsDocument>;
  destroy(): Promise<void>;
}

/** The part of the `pdfjs-dist` module this app uses, so a spec can stand in for the real one. */
export interface PdfJsModule {
  readonly version: string;
  readonly GlobalWorkerOptions: { workerSrc: string };
  getDocument(source: { data: Uint8Array; isEvalSupported: boolean }): PdfJsLoadingTask;
  readonly TextLayer: new (options: {
    textContentSource: ReadableStream;
    container: HTMLElement;
    viewport: PdfViewport;
  }) => { render(): Promise<void> };
}

/** Loads pdf.js on first use (ADR 0064), so it stays out of the main bundle. */
export const PDF_JS_LOADER = new InjectionToken<() => Promise<PdfJsModule>>('PDF_JS_LOADER', {
  providedIn: 'root',
  factory: () => () => import('pdfjs-dist'),
});

/**
 * Where the build copies the pdf.js worker (`assets` entry in `angular.json`). The file name has
 * no content hash, so `workerUrl` adds the pdf.js version: a browser never reuses a cached copy
 * of another version, or one cached with a wrong content type.
 */
export const PDF_WORKER_PATH = 'assets/pdfjs/pdf.worker.min.mjs';

/** One page of an opened PDF: its size, and drawing it with a text layer on top. */
export class PdfPage {
  constructor(
    private readonly module: PdfJsModule,
    private readonly page: PdfJsPage,
  ) {}

  /** The page size in CSS pixels at `scale` (1 is the size the PDF declares). */
  sizeAt(scale: number): PdfViewport {
    return this.page.getViewport({ scale });
  }

  /**
   * Draws the page into `canvas` at `scale` times the device pixel `density`, and the selectable
   * text over it in `textContainer` at `scale`.
   */
  async render(
    canvas: HTMLCanvasElement,
    textContainer: HTMLElement,
    scale: number,
    density: number,
  ): Promise<void> {
    const viewport = this.page.getViewport({ scale });
    const drawn = this.page.getViewport({ scale: scale * density });
    canvas.width = Math.floor(drawn.width);
    canvas.height = Math.floor(drawn.height);
    await this.page.render({ canvas, viewport: drawn }).promise;
    textContainer.style.setProperty('--scale-factor', String(scale));
    textContainer.style.setProperty('--total-scale-factor', String(scale));
    await new this.module.TextLayer({
      textContentSource: this.page.streamTextContent(),
      container: textContainer,
      viewport,
    }).render();
  }

  release(): void {
    this.page.cleanup();
  }
}

/** An opened PDF. `destroy` frees the worker's copy; call it when the preview closes. */
export class PdfDocument {
  constructor(
    private readonly module: PdfJsModule,
    private readonly document: PdfJsDocument,
    private readonly task: PdfJsLoadingTask,
  ) {}

  get pageCount(): number {
    return this.document.numPages;
  }

  async page(pageNumber: number): Promise<PdfPage> {
    return new PdfPage(this.module, await this.document.getPage(pageNumber));
  }

  destroy(): Promise<void> {
    return this.task.destroy();
  }
}

/** The only place that talks to pdf.js: loads it lazily, points it at the worker, opens a file. */
@Injectable({ providedIn: 'root' })
export class PdfEngine {
  private readonly load = inject(PDF_JS_LOADER);
  private readonly baseUri = inject(DOCUMENT).baseURI;

  /**
   * Opens PDF bytes. `isEvalSupported` is off so pdf.js never builds code from the file's
   * content; the file is untrusted (ADR 0064). Rejects when the file is not a readable PDF.
   */
  async open(data: ArrayBuffer): Promise<PdfDocument> {
    const module = await this.load();
    module.GlobalWorkerOptions.workerSrc = workerUrl(this.baseUri, module.version);
    const task = module.getDocument({ data: new Uint8Array(data), isEvalSupported: false });
    return new PdfDocument(module, await task.promise, task);
  }
}

/** The worker's address under `baseUri`, keyed to the pdf.js `version` that must run it. */
export function workerUrl(baseUri: string, version: string): string {
  const url = new URL(PDF_WORKER_PATH, baseUri);
  url.searchParams.set('v', version);
  return url.href;
}
